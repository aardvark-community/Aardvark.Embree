# Debugging Methodology

This document provides a minimal, repeatable workflow for diagnosing native interop issues in this repository.
Use it alongside the diagnostics tests under `src/Aardvark.Embree.Tests/Diagnostics`.

## 1) Reproduce with the smallest test
- Start with the closest existing diagnostic test in `src/Aardvark.Embree.Tests/Diagnostics`.
- If needed, clone a test and reduce it until it reproduces reliably.

## 2) Verify native library loading
- Ensure the correct platform native binaries are being used (Windows/Linux/macOS).
- Check that the Embree and TBB binaries in `libs/Native/Aardvark.Embree/...` match your platform.

## 3) Validate struct layouts
- Run `dotnet test src/Aardvark.Embree.Tests/Aardvark.Embree.Tests.csproj --filter FullyQualifiedName~StructSizeValidationTests`. The build compiles a C++ probe and compares managed sizes and offsets with native `sizeof`/`offsetof` in both directions (every public managed field, and every native field). `NativeExportTests` checks that every `[DllImport]` resolves in the loaded runtime.
- Use the matching Embree headers in `include/embree4`; never derive the expected native layout solely from the C# declaration. CMake and a platform C++ compiler are required.
- Run `NativeWriteBoundaryTests` to check guards after actual native intersections and point queries. Managed initialization alone cannot validate native writes.
- Heap-allocated Embree structs must be aligned to Embree requirements. Use `EmbreeMemory.AllocRayHit` and `EmbreeMemory.ValidateRayHitAlignment` for `RTCRayHit`. For ray packets, use `ValidateRayHit4Alignment`, `ValidateRayHit8Alignment`, and `ValidateRayHit16Alignment`. For point queries, quaternion decompositions, shared instance-array transform buffers and BVH primitives, use `ValidatePointQuery*Alignment`, `ValidateQuaternionDecompositionAlignment`, `ValidateTransformBufferAlignment` and `ValidateBuildPrimitiveAlignment`. Shared transform buffers need 16-byte alignment although the manual states 4 bytes for shared buffers: Embree 4.5.0 crashed on Linux whenever the pinned array happened not to be 16-byte aligned (measured). Pinned managed arrays are not reliably 16-byte aligned (measured); use `NativeMemory.AlignedAlloc`.

## 4) Validate buffers and formats
- Confirm buffer type, format, stride, and item counts match Embree expectations.
- Use the diagnostics P/Invoke tests as a reference for known-good formats.

## 5) Isolate callback issues
- Keep delegates alive for the full native lifetime (store them on the owning object).
- Avoid lambdas that capture short-lived locals for callbacks used by Embree.

## 6) Add a regression test
- Add a focused test in `src/Aardvark.Embree.Tests` that fails without the fix.
- Keep it deterministic and fast; avoid multi-threaded flakiness where possible.

## 7) Check the full run and its evidence
- Run `pwsh -File scripts/Test.ps1` after building the solution. A nonzero test-command exit code, missing results, or aborted run fails validation even if earlier tests passed.
- Inspect per-project TRX results and the managed Cobertura report in `TestResults`. API availability, test pass rate, managed coverage, and native ABI validation measure different things.
- Treat timing-sensitive crashes as unresolved until the cause is established. Crash diagnostics and isolated passing runs do not establish memory safety or identify TBB as the cause.

## References
- Diagnostics README: `src/Aardvark.Embree.Tests/Diagnostics/README.md`
- Embree headers: `include/embree4`
