# Aardvark.Embree tests

Tests target .NET 10, build with the .NET 10 SDK named in `global.json`, and use the bundled Embree 4.5.0 CPU runtime. Building the main test project also compiles a native layout probe, so install CMake and a platform C++ compiler (MSVC on Windows, GCC or Clang on Linux, Apple Clang on macOS).

## Build and run

From the repository root:

```powershell
dotnet tool restore
dotnet paket restore
dotnet build src/Aardvark.Embree.sln
pwsh -File scripts/Test.ps1
```

The script runs both test projects separately, collects managed coverage from the main suite, and writes per-project TRX results under `TestResults`. On Windows, `powershell -File scripts/Test.ps1` also works. A nonzero test-command exit code, aborted run, missing results, or zero executed tests fails validation. A passing summary from another project cannot override failure. After replacing native binaries, rebuild with `-p:AardvarkBuildForceNativeRepack=true` (see [native provenance](../../docs/NATIVE_DEPENDENCIES.md)).

`-Configuration` (default `Debug`) must match the build. `-Filter` takes a `dotnet test` filter; use `-Project` to run one project, so that a filter matching only that project does not trip the zero-executed check of the other:

```powershell
pwsh -File scripts/Test.ps1 -Project Aardvark.Embree.Tests -Filter "FullyQualifiedName~StructSizeValidationTests|FullyQualifiedName~NativeWriteBoundaryTests|FullyQualifiedName~NativeExportTests"
```

## What is verified

- `StructSizeValidationTests` compares 34 managed native structures with `sizeof`/`offsetof` values emitted by a separately compiled C++ probe, in both directions: every public managed field offset matches native, and every native field lies inside a managed field. The probe emits every field of each struct except the private `RTCBounds` padding. It also checks native ray-flag values and context initialization.
- `NativeExportTests` resolves every `[DllImport]` declaration against the loaded runtime.
- `ConstructorCleanupTests` injects managed failures after successive resource acquisitions and setup checkpoints, while retaining real Embree calls. It checks matching native releases, exception identity, borrowed-resource survival, native setup errors, memory pinning failures, subclass disposal isolation, and repeated/concurrent user-data disposal.
- `NativeWriteBoundaryTests` calls Embree with guarded scalar and packet buffers, checks instance-array primitive IDs, validates query contexts, and verifies per-lane point-query user pointers.
- `DeviceTests` requires the loaded runtime to be exactly 4.5.0, detecting stale extracted libraries.
- Existing functional tests exercise intersections, occlusion, geometry, motion blur, interpolation, callbacks, alignment, and resource handling.
- Diagnostic tests retain direct native/P/Invoke examples for isolating failures. Printed diagnostics alone are not proof of correctness.

## Coverage and exclusions

CI uploads TRX files and `coverage.cobertura.xml` as platform-specific artifacts. The collector includes the managed `Aardvark.Embree` assembly and excludes generated code. It reports line and branch coverage; it does not instrument the native Embree or TBB binaries. No 100% coverage claim or coverage threshold is implied.

API availability, test pass rate, managed coverage, native layout compatibility, and native write boundaries are separate checks. Test counts and skips should be read from the current TRX artifacts rather than historical hard-coded totals.

No test is skipped. `DirectPInvoke_InstanceArray_SetSharedBuffer` was skipped as crashing on Linux; the cause was a shared transform buffer that was not 16-byte aligned (a pinned managed array). The macOS ARM64 workflow retains its existing `Infinite` and `FlatBSpline` name exclusions. No new exclusions are introduced by the upgrade.

## Investigating crashes

Use `dotnet test --blame-crash` to collect crash diagnostics when needed. It is a diagnostic option, not a correctness fix or a guarantee that a run will complete. Earlier documentation attributed timing-sensitive crashes to accumulated Embree/TBB state without establishing a root cause. Treat such attribution as unverified, and do not infer memory safety from tests passing individually.

See [debugging methodology](../../docs/DEBUGGING_METHODOLOGY.md), [migration notes](../../docs/MIGRATION.md), and [native provenance](../../docs/NATIVE_DEPENDENCIES.md).
