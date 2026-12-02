# Native interop diagnostics

This directory contains C++ reference programs, direct P/Invoke tests, and mixed wrapper tests for isolating interop problems. The runtime and headers now target Embree 4.5.0.

## Automated contract and boundary checks

The main test-project build compiles `../NativeContract/layout_probe.cpp` using CMake and the platform C++ compiler. `StructSizeValidationTests` compares native `sizeof` and `offsetof` values with the managed declarations. `NativeWriteBoundaryTests` checks guard bytes after actual calls into Embree.

```powershell
dotnet test src/Aardvark.Embree.Tests/Aardvark.Embree.Tests.csproj --filter "FullyQualifiedName~StructSizeValidationTests|FullyQualifiedName~NativeWriteBoundaryTests"
dotnet test src/Aardvark.Embree.Tests/Aardvark.Embree.Tests.csproj --filter FullyQualifiedName~Diagnostics.PInvoke
```

The standalone programs under `Native/` remain manual reference tools. They are separate from the automated layout probe. Adjust their legacy local build paths if using their batch scripts.

## Debugging sequence

1. Reproduce the behavior with a small native program and the matching release headers and binaries.
2. Compare native and managed field offsets, complete sizes including padding, enum values, pointer signatures, and C++ boolean marshaling.
3. Reproduce through direct P/Invoke, using correctly aligned allocations.
4. Compare with wrapper behavior and inspect delegate lifetimes and initialization.
5. Add an assertion or native-write boundary check that detects the actual failure.

Diagnostic output is useful evidence, but a test that only prints values cannot detect a mismatch. A P/Invoke test can repeat the wrapper's mistake if both use the same incorrect declaration.

## Historical instance investigation

A November 2025 investigation recorded 229 passing tests after changes to instance queries. That was a historical pass rate, not measured code coverage. Its original explanation that `Incoherent` and `None` have different native behavior was incorrect: both flags equal zero in Embree 4. The 0.5.0 native probe checks this directly. Other changes made during that investigation may have affected its observed result; the old explanation does not establish a root cause.

## Allocation and lifetime requirements

Use `EmbreeMemory.AllocRayHit` and the matching alignment helpers for direct heap allocations. The wrapper retains its 32-byte macOS Intel heap-alignment policy for scalar ray/hit allocations. Native size, pointer alignment, and field packing are distinct requirements.

Keep delegates alive until the native call completes, and retain callbacks registered for later invocation until their registration ends. Do not allow managed exceptions to escape through a native callback.

See [full test instructions](../README.md), [debugging methodology](../../../docs/DEBUGGING_METHODOLOGY.md), and [upstream manual](../../../doc/README.md).
