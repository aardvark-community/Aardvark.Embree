# Aardvark.Embree tests

Tests target .NET 8 and use the bundled Embree 4.5.0 CPU runtime. Building the main test project also compiles a native layout probe, so install CMake and a platform C++ compiler (MSVC on Windows, GCC or Clang on Linux, Apple Clang on macOS).

## Build and run

From the repository root:

```powershell
dotnet tool restore
dotnet paket restore
dotnet build src/Aardvark.Embree.sln -m:1 -p:AardvarkBuildForceNativeRepack=true
pwsh -File scripts/Test.ps1
```

The script runs both test projects separately, collects managed coverage from the main suite, and writes per-project TRX results under `TestResults`. On Windows, `powershell -File scripts/Test.ps1` also works. A nonzero test-command exit code, aborted run, missing results, or zero executed tests fails validation. A passing summary from another project cannot override failure.

For a focused native check:

```powershell
dotnet test src/Aardvark.Embree.Tests/Aardvark.Embree.Tests.csproj --filter "FullyQualifiedName~StructSizeValidationTests|FullyQualifiedName~NativeWriteBoundaryTests"
```

## What is verified

- `StructSizeValidationTests` compares 32 managed native structures and their public field offsets with values emitted by a separately compiled C++ probe. It also checks native ray-flag values and context initialization.
- `NativeWriteBoundaryTests` calls Embree with guarded scalar and packet buffers, checks instance-array primitive IDs, validates query contexts, and verifies per-lane point-query user pointers.
- `DeviceTests` requires the loaded runtime to be exactly 4.5.0, detecting stale extracted libraries.
- Existing functional tests exercise intersections, occlusion, geometry, motion blur, interpolation, callbacks, alignment, and resource handling.
- Diagnostic tests retain direct native/P/Invoke examples for isolating failures. Printed diagnostics alone are not proof of correctness.

## Coverage and exclusions

CI uploads TRX files and `coverage.cobertura.xml` as platform-specific artifacts. The collector includes the managed `Aardvark.Embree` assembly and excludes generated code. It reports line and branch coverage; it does not instrument the native Embree or TBB binaries. No 100% coverage claim or coverage threshold is implied.

API availability, test pass rate, managed coverage, native layout compatibility, and native write boundaries are separate checks. Test counts and skips should be read from the current TRX artifacts rather than historical hard-coded totals.

Existing collision tests and one direct shared-buffer instance-array diagnostic remain explicitly skipped. The macOS ARM64 workflow retains its existing `Infinite` and `FlatBSpline` name exclusions. No new exclusions are introduced by the upgrade.

## Investigating crashes

Use `dotnet test --blame-crash` to collect crash diagnostics when needed. It is a diagnostic option, not a correctness fix or a guarantee that a run will complete. Earlier documentation attributed timing-sensitive crashes to accumulated Embree/TBB state without establishing a root cause. Treat such attribution as unverified, and do not infer memory safety from tests passing individually.

See [debugging methodology](../../docs/DEBUGGING_METHODOLOGY.md), [migration notes](../../docs/MIGRATION.md), and [native provenance](../../docs/NATIVE_DEPENDENCIES.md).
