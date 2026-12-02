# Embree 4.5.0 upgrade validation

Validation recorded on December 2, 2026 for Aardvark.Embree 0.5.0.

All four GitHub Actions pull-request workflows passed for commit [d17a057](https://github.com/aardvark-community/Aardvark.Embree/commit/d17a057), which contains the fixes from the PR review: [Windows](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46874163093), [Linux](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46874162917), [macOS x64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46874163080), and [macOS ARM64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46874162873). Their downloaded TRX and coverage artifacts were inspected, and the build logs contain no compiler, MSBuild or NuGet warnings. No test run logged an Embree error; `Device.CheckError` throws for every Embree error.

## Executed checks

| Environment | Main suite | Diagnostic suite | Native contract |
| --- | --- | --- | --- |
| Windows x64, .NET 8 (local and CI) | 1,247 passed, 1 skip, 0 failures | 5 passed | 34 structures matched MSVC in both directions; every `[DllImport]` resolved |
| Linux x64, .NET 8 (CI) | 1,247 passed, 1 skip, 0 failures | 5 passed | 34 structures matched GCC in both directions; every `[DllImport]` resolved |
| macOS 15 x64, .NET 8 (CI) | 1,247 passed, 1 skip, 0 failures | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |
| macOS 15 ARM64, .NET 8 (CI) | 1,228 passed, 1 skip, 0 failures; 19 cases excluded by existing filters | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |

"Both directions" means every public managed field offset equals the native `offsetof`, and every native field lies inside a public managed field. The skipped test is `DirectPInvoke_InstanceArray_SetSharedBuffer`, recorded as crashing on Linux. Its root cause is not established.

The five diagnostic tests return early on non-macOS platforms, so their passing status on Windows and Linux does not validate their macOS-specific paths. Both macOS jobs passed them. No new test exclusions were added; the existing macOS ARM64 `Infinite` and `FlatBSpline` filters excluded 19 cases.

The Windows Release build passed all 86 focused native-contract, export and native-write checks (`StructSizeValidationTests`, `NativeExportTests`, `NativeWriteBoundaryTests`).

## Measured managed coverage

| Platform | Lines covered | Branches covered |
| --- | --- | --- |
| Windows x64 | 2,311 / 2,953 (78.25%) | 466 / 704 (66.19%) |
| Linux x64 | 2,311 / 2,953 (78.25%) | 466 / 704 (66.19%) |
| macOS x64 | 2,312 / 2,953 (78.29%) | 466 / 704 (66.19%) |
| macOS ARM64 | 2,308 / 2,953 (78.15%) | 466 / 704 (66.19%) |

The collector includes `Aardvark.Embree` and excludes `GeneratedCodeAttribute`. Compiler-generated lambda bodies are not excluded by configuration. Native Embree/TBB code is not instrumented. These are measured baselines, not a 100% coverage claim.

CI artifacts are attached to the linked runs as `test-results-windows-x64`, `test-results-linux-x64`, `test-results-macos-x64`, and `test-results-macos-arm64`. Result totals and skip names come from their TRX files.

## Packaging and CI behavior

The native binaries and headers are unchanged since commit [9e614b3](https://github.com/aardvark-community/Aardvark.Embree/commit/9e614b3901c528c61a304c7f43ecf36b729fcb40) (`git diff 9e614b3..d17a057 -- libs include` is empty). The following checks were performed at that commit and were not repeated:

- All four downloaded CPU distributions matched their published SHA-256 digests; see [native provenance](NATIVE_DEPENDENCIES.md).
- All 21 embedded native files matched the repository binaries by SHA-256. Loader aliases matched their corresponding versioned libraries.
- Windows dependencies and Linux `ldd` resolution were checked. Both macOS architectures have the correct Mach-O CPU type, load TBB through `@rpath/libtbb.12.dylib`, and retain Embree's `@loader_path` search path.
- `dotnet aardpack src/Aardvark.Embree.sln --notag` produced `bin/pack/Aardvark.Embree.0.5.0.nupkg`; no publication was performed.
- Fresh package consumers outside the repository passed native version, triangle intersection, and occlusion checks on Windows and Linux with repository library-path variables unset.
- Fault-injection checks confirmed that a printed passing summary cannot override a nonzero main-suite or diagnostic-suite exit code. Missing TRX, missing coverage, and zero executed tests also fail the runner; a valid successful fixture passes.

The ImageSharp test dependency was removed; restore no longer reports its NU1902/NU1903 vulnerability warnings.

## Review and remaining limits

A PR review of commit 9e614b3 reported 15 findings. All were resolved; the per-finding resolution, including which changes had no failing-first test, is recorded in the pull request. Notable corrections:

- removal of two bindings without a native export;
- the `rtcInterpolateN` signature;
- closest-point queries through instances;
- argument filters in instanced packet queries;
- loss of collision results under Embree's parallel callbacks.

Two problems found during that work were also fixed:
- **Buffer offsets.** Geometry constructors over existing buffers mixed byte and element offsets, ignored the offset in updates, and disposed the caller's buffers. They now take element offsets, validate ranges, apply the offset, and leave the buffers to the caller.
- **Logged errors.** `Device.CheckError` logged InvalidArgument and InvalidOperation instead of throwing. It now throws for every error, and the suite runs without a single Embree error.

Remaining limits:
- **One skip.** The skipped shared-buffer instance-array diagnostic remains.
- **Windows-only measurements.** Exported names, collision pair semantics and scalar filter behaviour were measured on Windows x64. The tests that encode them passed on all four platforms.

Merging and publication remain separate from this validation.
