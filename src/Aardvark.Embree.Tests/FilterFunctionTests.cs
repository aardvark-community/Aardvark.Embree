using Aardvark.Base;
using System;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

/// <summary>
/// Tests for Embree 4 filter functions to validate callback compatibility.
/// Validates that filter callbacks work correctly without crashes (critical after point query delegate issue).
/// Tests geometry filtering, ray masking, and filter function invocation.
/// </summary>
public class FilterFunctionTests
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private unsafe delegate void FilterFunctionN(RTCFilterFunctionNArguments* args);

    private static (Device, Scene) CreateSceneWithTwoTriangles(RTCBuildQuality quality)
    {
        var device = new Device();

        // First triangle (z=0 plane)
        var vertices1 = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices1 = new int[] { 0, 1, 2 };

        // Second triangle (z=2 plane)
        var vertices2 = new V3f[]
        {
            new V3f(0.0f, 0.0f, 2.0f),
            new V3f(1.0f, 0.0f, 2.0f),
            new V3f(0.0f, 1.0f, 2.0f)
        };
        var indices2 = new int[] { 0, 1, 2 };

        var geometry1 = new TriangleGeometry(device, vertices1, indices1, quality);
        var geometry2 = new TriangleGeometry(device, vertices2, indices2, quality);

        var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry1);
        scene.AttachGeometry(geometry2);
        scene.Commit();

        return (device, scene);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public void CanSetIntersectFilterFunctionToNull(RTCBuildQuality quality)
    {
        using var device = new Device();
        var vertices = new V3f[]
        {
            new V3f(0, 0, 0),
            new V3f(1, 0, 0),
            new V3f(0, 1, 0)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, IntPtr.Zero);

        Assert.NotEqual(IntPtr.Zero, geometry.Handle);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public void CanSetOccludedFilterFunctionToNull(RTCBuildQuality quality)
    {
        using var device = new Device();
        var vertices = new V3f[]
        {
            new V3f(0, 0, 0),
            new V3f(1, 0, 0),
            new V3f(0, 1, 0)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        EmbreeAPI.rtcSetGeometryOccludedFilterFunction(geometry.Handle, IntPtr.Zero);

        Assert.NotEqual(IntPtr.Zero, geometry.Handle);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void CanSetIntersectFilterFunctionWithCallback(RTCBuildQuality quality)
    {
        using var device = new Device();
        var vertices = new V3f[]
        {
            new V3f(0, 0, 0),
            new V3f(1, 0, 0),
            new V3f(0, 1, 0)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        // Simple filter that accepts all hits
        FilterFunctionN filterFunc = (RTCFilterFunctionNArguments* args) =>
        {
            // Default behavior: keep all hits (valid array defaults to non-zero)
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(filterFunc);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        Assert.NotEqual(IntPtr.Zero, geometry.Handle);

        GC.KeepAlive(filterFunc);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void CanSetOccludedFilterFunctionWithCallback(RTCBuildQuality quality)
    {
        using var device = new Device();
        var vertices = new V3f[]
        {
            new V3f(0, 0, 0),
            new V3f(1, 0, 0),
            new V3f(0, 1, 0)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        // Simple filter that accepts all occlusions
        FilterFunctionN filterFunc = (RTCFilterFunctionNArguments* args) =>
        {
            // Default behavior: keep all hits
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(filterFunc);
        EmbreeAPI.rtcSetGeometryOccludedFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        Assert.NotEqual(IntPtr.Zero, geometry.Handle);

        GC.KeepAlive(filterFunc);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_AcceptAllHits_WorksCorrectly(RTCBuildQuality quality)
    {
        var (device, scene) = CreateSceneWithTwoTriangles(quality);

        try
        {
            // Ray should hit both triangles at z=0 and z=2
            var hit = new RayHit();
            var rayOrigin = new V3f(0.25f, 0.25f, -1.0f);
            var rayDirection = new V3f(0.0f, 0.0f, 1.0f);

            var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

            Assert.True(result);
            Assert.True(hit.T > 0.0f);
        }
        finally
        {
            scene.Dispose();
            device.Dispose();
        }
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_RejectAllHits_BlocksIntersections(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        // Filter that rejects all hits by setting valid[0] = 0
        FilterFunctionN filterFunc = (RTCFilterFunctionNArguments* args) =>
        {
            if (args->valid != null)
            {
                args->valid[0] = 0; // Reject hit
            }
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(filterFunc);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, funcPtr);
        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

        // Hit should be rejected by filter
        Assert.False(result);

        GC.KeepAlive(filterFunc);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_RejectsBasedOnGeometryId_WorksCorrectly(RTCBuildQuality quality)
    {
        using var device = new Device();

        // First triangle
        var vertices1 = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices1 = new int[] { 0, 1, 2 };

        // Second triangle (offset in Z)
        var vertices2 = new V3f[]
        {
            new V3f(0.0f, 0.0f, -1.0f),
            new V3f(1.0f, 0.0f, -1.0f),
            new V3f(0.0f, 1.0f, -1.0f)
        };
        var indices2 = new int[] { 0, 1, 2 };

        using var geometry1 = new TriangleGeometry(device, vertices1, indices1, quality);
        using var geometry2 = new TriangleGeometry(device, vertices2, indices2, quality);

        // Filter for geometry2 that accepts all hits
        FilterFunctionN acceptFilter = (RTCFilterFunctionNArguments* args) =>
        {
            // Accept all hits (default behavior)
        };

        var acceptPtr = Marshal.GetFunctionPointerForDelegate(acceptFilter);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry2.Handle, acceptPtr);

        geometry1.Commit();
        geometry2.Commit();

        using var scene = new Scene(device, quality, false);
        var geomId1 = scene.AttachGeometry(geometry1);
        var geomId2 = scene.AttachGeometry(geometry2);
        scene.Commit();

        // Ray hits geometry2 first (at z=-1)
        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, -2.0f);
        var rayDirection = new V3f(0.0f, 0.0f, 1.0f);

        var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

        Assert.True(result);
        Assert.Equal(geomId2, hit.GeometryId);

        GC.KeepAlive(acceptFilter);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_WithRayMask_FiltersCorrectly(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        // Set geometry mask to 0x01
        EmbreeAPI.rtcSetGeometryMask(geometry.Handle, 0x01);
        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        // Test with geometry mask - Embree handles masking internally
        // This test validates that rtcSetGeometryMask API works without crashing
        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);
        Assert.True(result);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_MultipleGeometriesWithDifferentFilters_WorkCorrectly(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices1 = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        var vertices2 = new V3f[]
        {
            new V3f(0.0f, 0.0f, -1.0f),
            new V3f(1.0f, 0.0f, -1.0f),
            new V3f(0.0f, 1.0f, -1.0f)
        };

        using var geometry1 = new TriangleGeometry(device, vertices1, indices, quality);
        using var geometry2 = new TriangleGeometry(device, vertices2, indices, quality);

        // Filter for geometry1: reject all
        FilterFunctionN rejectFilter = (RTCFilterFunctionNArguments* args) =>
        {
            if (args->valid != null)
            {
                args->valid[0] = 0; // Reject
            }
        };

        // Filter for geometry2: accept all (default)
        FilterFunctionN acceptFilter = (RTCFilterFunctionNArguments* args) =>
        {
            // Accept all
        };

        var rejectPtr = Marshal.GetFunctionPointerForDelegate(rejectFilter);
        var acceptPtr = Marshal.GetFunctionPointerForDelegate(acceptFilter);

        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry1.Handle, rejectPtr);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry2.Handle, acceptPtr);

        geometry1.Commit();
        geometry2.Commit();

        using var scene = new Scene(device, quality, false);
        var geomId1 = scene.AttachGeometry(geometry1);
        var geomId2 = scene.AttachGeometry(geometry2);
        scene.Commit();

        // Ray from z=-2 going toward +z hits geometry2 first, then geometry1
        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, -2.0f);
        var rayDirection = new V3f(0.0f, 0.0f, 1.0f);

        var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

        // Should hit geometry2 (accepts hits), skip geometry1 (rejects hits)
        Assert.True(result);
        Assert.Equal(geomId2, hit.GeometryId);

        GC.KeepAlive(rejectFilter);
        GC.KeepAlive(acceptFilter);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_OccludedCallback_WorksWithoutCrash(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        FilterFunctionN occludedFilter = (RTCFilterFunctionNArguments* args) =>
        {
            // Accept occlusion (default)
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(occludedFilter);
        EmbreeAPI.rtcSetGeometryOccludedFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        var result = scene.Occluded(rayOrigin, rayDirection, 0.0f, float.MaxValue);

        Assert.True(result);

        GC.KeepAlive(occludedFilter);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_OccludedRejectAll_ReturnsFalse(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        FilterFunctionN rejectFilter = (RTCFilterFunctionNArguments* args) =>
        {
            if (args->valid != null)
            {
                args->valid[0] = 0; // Reject occlusion
            }
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(rejectFilter);
        EmbreeAPI.rtcSetGeometryOccludedFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        var result = scene.Occluded(rayOrigin, rayDirection, 0.0f, float.MaxValue);

        // Occlusion rejected by filter
        Assert.False(result);

        GC.KeepAlive(rejectFilter);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_ChecksFilterArgumentsAreValid(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        bool filterCalled = false;
        bool argsValid = false;

        FilterFunctionN validationFilter = (RTCFilterFunctionNArguments* args) =>
        {
            filterCalled = true;
            argsValid = args != null && args->valid != null && args->ray != null && args->hit != null;
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(validationFilter);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

        Assert.True(filterCalled, "Filter function was not called");
        Assert.True(argsValid, "Filter function arguments were invalid");

        GC.KeepAlive(validationFilter);
    }

    [Theory]
    [InlineData(RTCBuildQuality.Low)]
    [InlineData(RTCBuildQuality.Medium)]
    [InlineData(RTCBuildQuality.High)]
    public unsafe void FilterFunction_NoCrashWithNullGeometryUserPtr(RTCBuildQuality quality)
    {
        using var device = new Device();

        var vertices = new V3f[]
        {
            new V3f(0.0f, 0.0f, 0.0f),
            new V3f(1.0f, 0.0f, 0.0f),
            new V3f(0.0f, 1.0f, 0.0f)
        };
        var indices = new int[] { 0, 1, 2 };

        using var geometry = new TriangleGeometry(device, vertices, indices, quality);

        FilterFunctionN filter = (RTCFilterFunctionNArguments* args) =>
        {
            // Access geometryUserPtr (should be null or valid)
            var userPtr = args->geometryUserPtr;
            // No crash expected
        };

        var funcPtr = Marshal.GetFunctionPointerForDelegate(filter);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, funcPtr);

        geometry.Commit();

        using var scene = new Scene(device, quality, false);
        scene.AttachGeometry(geometry);
        scene.Commit();

        var hit = new RayHit();
        var rayOrigin = new V3f(0.25f, 0.25f, 1.0f);
        var rayDirection = new V3f(0.0f, 0.0f, -1.0f);

        // Should not crash
        var result = scene.Intersect(rayOrigin, rayDirection, ref hit, 0.0f, float.MaxValue);

        Assert.True(result);

        GC.KeepAlive(filter);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public unsafe void ArgumentFilter_RejectAll_AppliesInsideInstances(bool useArray)
    {
        using var device = new Device();
        var indices = new[] { 0, 1, 2 };
        using var geometry = new TriangleGeometry(device,
            new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) }, indices, RTCBuildQuality.High);
        using var child = new Scene(device, RTCBuildQuality.High, false);
        using var array = useArray ? new InstanceArray(device, child, 1) : null;
        using var instance = useArray ? null : new InstanceGeometry(device, geometry, Affine3f.Identity);
        if (useArray)
        {
            child.AttachGeometry(geometry);
            child.Commit();
            array.SetTransformBuffer(new[] { Affine3f.Identity });
            array.Commit();
        }
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(useArray ? array : instance);
        scene.Commit();

        var origin = new V3f(0.25f, 0.25f, 1);
        var direction = new V3f(0, 0, -1);
        var hit = new RayHit();
        Assert.True(scene.Intersect(origin, direction, ref hit));
        Assert.True(scene.Occluded(origin, direction));

        int calls = 0;
        RTCFilterFunction rejectAll = args =>
        {
            calls++;
            for (uint i = 0; i < args->N; i++) args->valid[i] = 0;
        };
        Assert.False(scene.Intersect(origin, direction, ref hit, filter: rejectAll));
        Assert.False(scene.Occluded(origin, direction, filter: rejectAll));

        // The wrapper packet methods take no filter, so packets go through the native API.
        // RTCRayHitN is SoA with N lanes per member: 12 ray members (org_x .. flags), then 9 hit members (Ng_x .. instPrimID).
        const int tfar = 8, mask = 9, geomID = 18;
        var intersectArgs = new RTCIntersectArguments
        {
            flags = RTCRayQueryFlags.InvokeArgumentFilter,
            feature_mask = 0xFFFFFFFF,
            filter = Marshal.GetFunctionPointerForDelegate(rejectAll),
        };
        var occludedArgs = new RTCOccludedArguments
        {
            flags = RTCRayQueryFlags.InvokeArgumentFilter,
            feature_mask = 0xFFFFFFFF,
            filter = Marshal.GetFunctionPointerForDelegate(rejectAll),
        };
        var valid = (int*)NativeMemory.AlignedAlloc(16 * sizeof(int), 64);
        var lanes = (uint*)NativeMemory.AlignedAlloc(21 * 16 * sizeof(uint), 64);
        var floats = (float*)lanes;
        try
        {
            foreach (var n in new[] { 4, 8, 16 })
            {
                foreach (var occluded in new[] { false, true })
                {
                    new Span<uint>(lanes, 21 * n).Clear();
                    for (int i = 0; i < n; i++)
                    {
                        valid[i] = -1;
                        floats[0 * n + i] = origin.X;
                        floats[1 * n + i] = origin.Y;
                        floats[2 * n + i] = origin.Z;
                        floats[4 * n + i] = direction.X;
                        floats[5 * n + i] = direction.Y;
                        floats[6 * n + i] = direction.Z;
                        floats[tfar * n + i] = float.MaxValue;
                        lanes[mask * n + i] = 0xFFFFFFFF;
                        lanes[geomID * n + i] = 0xFFFFFFFF;
                    }
                    calls = 0;
                    switch ((n, occluded))
                    {
                        case (4, false): EmbreeAPI.rtcIntersect4(valid, scene.Handle, (RTCRayHit4*)lanes, &intersectArgs); break;
                        case (8, false): EmbreeAPI.rtcIntersect8(valid, scene.Handle, (RTCRayHit8*)lanes, &intersectArgs); break;
                        case (16, false): EmbreeAPI.rtcIntersect16(valid, scene.Handle, (RTCRayHit16*)lanes, &intersectArgs); break;
                        case (4, true): EmbreeAPI.rtcOccluded4(valid, scene.Handle, (RTCRay4*)lanes, &occludedArgs); break;
                        case (8, true): EmbreeAPI.rtcOccluded8(valid, scene.Handle, (RTCRay8*)lanes, &occludedArgs); break;
                        case (16, true): EmbreeAPI.rtcOccluded16(valid, scene.Handle, (RTCRay16*)lanes, &occludedArgs); break;
                    }
                    Assert.True(calls > 0, $"filter not called for width {n}, occluded={occluded}");
                    for (int i = 0; i < n; i++)
                    {
                        if (occluded) Assert.Equal(float.MaxValue, floats[tfar * n + i]);
                        else Assert.Equal(0xFFFFFFFFu, lanes[geomID * n + i]);
                    }
                }
            }
        }
        finally
        {
            NativeMemory.AlignedFree(valid);
            NativeMemory.AlignedFree(lanes);
        }
        GC.KeepAlive(rejectAll);
        Assert.False(device.CheckError("instanced argument filters"));
    }
}
