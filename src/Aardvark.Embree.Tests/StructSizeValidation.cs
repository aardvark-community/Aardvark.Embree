using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

internal static class NativeContract
{
    private static readonly Lazy<Dictionary<string, long>> values = new(ReadProbe);
    public static long Value(string key) => values.Value[key];

    private static Dictionary<string, long> ReadProbe()
    {
        var executable = Path.Combine(AppContext.BaseDirectory,
            "embree-layout-probe" + (OperatingSystem.IsWindows() ? ".exe" : ""));
        Assert.True(File.Exists(executable), $"Native layout probe is missing: {executable}. Build the test project with CMake and a C++ compiler installed.");
        using var process = Process.Start(new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        Assert.NotNull(process);
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(30_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Native layout probe timed out.");
        }
        var output = standardOutput.GetAwaiter().GetResult();
        Assert.True(process.ExitCode == 0, standardError.GetAwaiter().GetResult());
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim().Split('='))
            .ToDictionary(parts => parts[0], parts => long.Parse(parts[1]));
    }
}

public class StructSizeValidationTests
{
    public static IEnumerable<object[]> NativeTypes()
    {
        var types = new[]
        {
            typeof(RTCBounds), typeof(RTCLinearBounds), typeof(RTCRay), typeof(RTCHit), typeof(RTCRayHit),
            typeof(RTCRay4), typeof(RTCHit4), typeof(RTCRayHit4),
            typeof(RTCRay8), typeof(RTCHit8), typeof(RTCRayHit8),
            typeof(RTCRay16), typeof(RTCHit16), typeof(RTCRayHit16),
            typeof(RTCPointQuery), typeof(RTCPointQuery4), typeof(RTCPointQuery8), typeof(RTCPointQuery16),
            typeof(RTCPointQueryContext), typeof(RTCRayQueryContext), typeof(RTCPointQueryFunctionArguments),
            typeof(RTCIntersectArguments), typeof(RTCOccludedArguments), typeof(RTCFilterFunction1Arguments),
            typeof(RTCFilterFunctionNArguments), typeof(RTCIntersectFunctionNArguments), typeof(RTCOccludedFunctionNArguments),
            typeof(RTCQuaternionDecomposition), typeof(RTCCollision), typeof(RTCDisplacementFunctionNArguments),
            typeof(RTCBuildPrimitive), typeof(RTCBuildArguments),
        };
        return types.Select(type => new object[] { type });
    }

    [Theory]
    [MemberData(nameof(NativeTypes))]
    public void ManagedLayout_MatchesNativeCompiler(Type type)
    {
        var nativeType = type == typeof(RTCFilterFunction1Arguments) ? nameof(RTCFilterFunctionNArguments) : type.Name;
        Assert.Equal(NativeContract.Value($"sizeof.{nativeType}"), Marshal.SizeOf(type));
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            var nativeField = NativeField(type, field.Name);
            Assert.Equal(NativeContract.Value($"offsetof.{nativeType}.{nativeField}"),
                Marshal.OffsetOf(type, field.Name).ToInt64());
        }
    }

    private static string NativeField(Type type, string field)
    {
        if (type == typeof(RTCBounds)) return field == "lower" ? "lower_x" : "upper_x";
        if (type == typeof(RTCRay)) return field switch { "org" => "org_x", "dir" => "dir_x", _ => field };
        if (type == typeof(RTCHit)) return field switch
        {
            "Ng" => "Ng_x", "uv" => "u", "instID_0" => "instID", "instPrimID_0" => "instPrimID", _ => field,
        };
        if (type == typeof(RTCPointQuery) && field == "p") return "x";
        if (type == typeof(RTCQuaternionDecomposition)) return field switch
        {
            "scale" => "scale_x", "skew" => "skew_xy", "shift" => "shift_x",
            "quaterinion" => "quaternion_r", "translation" => "translation_x", _ => field,
        };
        return field;
    }

    [Fact]
    public void NativeConfigurationAndRayFlags_MatchBindings()
    {
        Assert.Equal(40500, NativeContract.Value("RTC_VERSION"));
        Assert.Equal(1, NativeContract.Value("RTC_MAX_INSTANCE_LEVEL_COUNT"));
        Assert.Equal(0, NativeContract.Value("RTC_MIN_WIDTH"));
        Assert.Equal((long)RTCRayQueryFlags.None, NativeContract.Value("RTC_RAY_QUERY_FLAG_NONE"));
        Assert.Equal((long)RTCRayQueryFlags.Incoherent, NativeContract.Value("RTC_RAY_QUERY_FLAG_INCOHERENT"));
        Assert.Equal((long)RTCRayQueryFlags.Coherent, NativeContract.Value("RTC_RAY_QUERY_FLAG_COHERENT"));
        Assert.Equal((long)RTCRayQueryFlags.InvokeArgumentFilter, NativeContract.Value("RTC_RAY_QUERY_FLAG_INVOKE_ARGUMENT_FILTER"));
    }

    [Fact]
    public void ContextInitializers_InitializeBothInstanceIdsAndStackSize()
    {
        var ray = new RTCRayQueryContext();
        EmbreeAPI.rtcInitRayQueryContext(ref ray);
        Assert.Equal(uint.MaxValue, ray.instID);
        Assert.Equal(uint.MaxValue, ray.instPrimID);
        var point = new RTCPointQueryContext { instStackSize = 42 };
        EmbreeAPI.rtcInitPointQueryContext(ref point);
        Assert.Equal(uint.MaxValue, point.instID);
        Assert.Equal(uint.MaxValue, point.instPrimID);
        Assert.Equal(0u, point.instStackSize);
    }
}
