# Embree 4.5.0 upgrade validation

Validation recorded on December 2, 2026 for Aardvark.Embree 0.5.0.

All four GitHub Actions pull-request workflows passed for commit [a8d273a](https://github.com/aardvark-community/Aardvark.Embree/commit/a8d273a), which contains the fixes from the PR review: [Windows](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46878218612), [Linux](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46878218522), [macOS x64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46878218590), and [macOS ARM64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46878218395). Their downloaded TRX and coverage artifacts were inspected, and the build logs contain no compiler, MSBuild or NuGet warnings. No test run logged an Embree error; `Device.CheckError` throws for every Embree error.

## Executed checks

| Environment | Main suite | Diagnostic suite | Native contract |
| --- | --- | --- | --- |
| Windows x64, .NET 8 (local and CI) | 1,251 passed, 0 skips, 0 failures | 5 passed | 34 structures matched MSVC in both directions; every `[DllImport]` resolved |
| Linux x64, .NET 8 (CI) | 1,251 passed, 0 skips, 0 failures | 5 passed | 34 structures matched GCC in both directions; every `[DllImport]` resolved |
| macOS 15 x64, .NET 8 (CI) | 1,251 passed, 0 skips, 0 failures | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |
| macOS 15 ARM64, .NET 8 (CI) | 1,232 passed, 0 skips, 0 failures; 19 cases excluded by existing filters | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |

"Both directions" means every public managed field offset equals the native `offsetof`, and every native field lies inside a public managed field. No test is skipped. `DirectPInvoke_InstanceArray_SetSharedBuffer`, previously skipped as crashing on Linux, passes on all four platforms; the crash came from a shared transform buffer that was not 16-byte aligned (see below).

The five diagnostic tests return early on non-macOS platforms, so their passing status on Windows and Linux does not validate their macOS-specific paths. Both macOS jobs passed them. No new test exclusions were added; the existing macOS ARM64 `Infinite` and `FlatBSpline` filters excluded 19 cases.

The Windows Release build of commit ce28dd2 passed all 86 focused native-contract, export and native-write checks (`StructSizeValidationTests`, `NativeExportTests`, `NativeWriteBoundaryTests`); those test classes are unchanged since. All eight examples in `Aardvark.Embree.Examples` ran without an exception on Windows.

## Measured managed coverage

| Platform | Lines covered | Branches covered |
| --- | --- | --- |
| Windows x64 | 2,346 / 2,976 (78.83%) | 467 / 704 (66.33%) |
| Linux x64 | 2,346 / 2,976 (78.83%) | 467 / 704 (66.33%) |
| macOS x64 | 2,347 / 2,976 (78.86%) | 467 / 704 (66.33%) |
| macOS ARM64 | 2,343 / 2,976 (78.72%) | 467 / 704 (66.33%) |

The collector includes `Aardvark.Embree` and excludes `GeneratedCodeAttribute`. Compiler-generated lambda bodies are not excluded by configuration. Native Embree/TBB code is not instrumented. These are measured baselines, not a 100% coverage claim.

CI artifacts are attached to the linked runs as `test-results-windows-x64`, `test-results-linux-x64`, `test-results-macos-x64`, and `test-results-macos-arm64`. Result totals and skip names come from their TRX files.

## Packaging and CI behavior

Repeated on Windows:
- At commit bdb542b, with aardpack 2.0.6, from a fresh worktree: `dotnet aardpack src/Aardvark.Embree.sln --notag` built the solution (0 warnings, 0 errors) and produced `bin/pack/Aardvark.Embree.0.5.0.nupkg`, with dependency `Aardvark.Base [5.3.19,5.4.0)` and the current release notes. All 21 files in the embedded `native.zip` matched the repository binaries by SHA-256.
- At commit a1519a8, after updating aardpack and Aardvark.Build to 2.0.7: the same command, run with `--dry-run`, built with 0 warnings and 0 errors and packed version 0.5.0 with the same dependency. The full test suites passed.
- No publication was performed.

aardpack 2.0.6 and 2.0.7 start their build with an empty first `PATH` entry. Embree's `global.json` names SDK `8.0.0`; no SDK folder has exactly that name, so the FAKE library falls back to the bare `dotnet.exe` and prepends its empty directory. In shells that set `NoDefaultCurrentDirectoryInExePath=1`, cmd.exe then cannot resolve any command name, so the build's `dotnet paket restore` fails with exit code 9009. Unset the variable before running aardpack; a fix is proposed in [aardvark.build#8](https://github.com/aardvark-platform/aardvark.build/pull/8).

The native binaries and headers are unchanged since commit [9e614b3](https://github.com/aardvark-community/Aardvark.Embree/commit/9e614b3901c528c61a304c7f43ecf36b729fcb40) (`git diff 9e614b3..a8d273a -- libs include` is empty). The following checks were performed at that commit and were not repeated:

- All four downloaded CPU distributions matched their published SHA-256 digests; see [native provenance](NATIVE_DEPENDENCIES.md).
- Loader aliases matched their corresponding versioned libraries.
- Windows dependencies and Linux `ldd` resolution were checked. Both macOS architectures have the correct Mach-O CPU type, load TBB through `@rpath/libtbb.12.dylib`, and retain Embree's `@loader_path` search path.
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

Problems found during that work were also fixed:
- **Buffer offsets.** Geometry constructors over existing buffers mixed byte and element offsets, ignored the offset in updates, and disposed the caller's buffers. They now take element offsets, validate ranges before creating the native geometry, apply the offset, and leave the buffers to the caller.
- **Logged errors.** `Device.CheckError` logged InvalidArgument and InvalidOperation instead of throwing. It now throws for every error, and the suite runs without a single Embree error.
- **Shared transform alignment.** Embree 4.5.0 on Linux crashed when a shared instance-array transform buffer was not 16-byte aligned. Measured in WSL: a pinned `M44f[]` crashed in 4 of 4 runs where it was not 16-byte aligned and in none where it was, while 64-byte aligned native memory passed 10 of 10. `InstanceArray.SetSharedTransformBuffer` now validates the alignment.

Remaining limits:
- **Windows-only measurements.** Exported names, collision pair semantics and scalar filter behaviour were measured on Windows x64. The tests that encode them passed on all four platforms.
- **Constructor failures.** A geometry constructor that fails after creating the native geometry, because Embree reports an error during setup, does not release that geometry. The library has no finalizers. Range validation of the buffer constructors runs before creation.

Merging and publication remain separate from this validation.
