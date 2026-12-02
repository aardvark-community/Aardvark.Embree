using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

public class NativeExportTests
{
    [Fact]
    public void EveryDllImport_ResolvesToNativeExport()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var checkedCount = 0;
        var missing = new List<string>();
        foreach (var type in typeof(EmbreeAPI).Assembly.GetTypes())
        {
            foreach (var method in type.GetMethods(all))
            {
                var import = method.GetCustomAttribute<DllImportAttribute>();
                if (import == null) continue;
                checkedCount++;
                try { Marshal.Prelink(method); }
                catch (EntryPointNotFoundException) { missing.Add(import.EntryPoint ?? method.Name); }
            }
        }
        Assert.True(checkedCount > 0);
        Assert.Empty(missing);
    }
}
