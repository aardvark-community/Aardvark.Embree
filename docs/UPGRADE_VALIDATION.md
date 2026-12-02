# Embree 4.5.0 upgrade validation

Validation recorded on December 2, 2026 for Aardvark.Embree 0.5.0.

## Executed checks

| Environment | Main suite | Diagnostic suite | Native contract |
| --- | --- | --- | --- |
| Windows x64, .NET 8 | 1,189 passed, 11 existing skips, 0 failures | 5 passed | 32 structures and public offsets matched MSVC |
| Ubuntu 24.04 x64 under WSL, .NET 8 | 1,189 passed, 11 existing skips, 0 failures | 5 passed | 32 structures and public offsets matched GCC |
| macOS x64 / ARM64 | Not executed locally; platform CI configured | Not executed locally | Release header configuration and binary dependencies inspected; runtime CI pending |

The five diagnostic tests return early on non-macOS platforms; their passing status on Windows/Linux does not validate their macOS-specific paths. The actual scalar/packet guard tests and contract tests run on both Windows and Linux.

Both full suites completed without the historical crash-diagnostic workaround. This is an observation, not proof of the cause of earlier crashes. No new test exclusions were added. Existing macOS ARM64 name filters are retained.

The release build also passed all 46 focused native-contract, native-write, context, flag, and runtime-version checks on Windows. The guard cases cover scalar and packet intersections, instance-array primitive IDs, regular and array instance point-query contexts, per-lane query user pointers, quaternion pointer passing, and argument filters across a collection.

## Measured managed coverage

Windows and Linux each reported:

- Lines: **2,165 / 2,994 (72.31%)**.
- Branches: **416 / 698 (59.59%)**.

The collector includes `Aardvark.Embree` and excludes `GeneratedCodeAttribute`. Compiler-generated lambda bodies are not excluded by configuration. Native Embree/TBB code is not instrumented. These are measured baselines, not a 100% coverage claim.

TRX and Cobertura artifacts are under `TestResults/windows-final` and `TestResults/linux-ci` locally. CI uploads equivalent per-platform artifacts. Result totals and skip names come from the current TRX files.

## Packaging and CI behavior

- All four downloaded CPU distributions matched their published SHA-256 digests; see [native provenance](NATIVE_DEPENDENCIES.md).
- All 21 embedded native files matched the repository binaries by SHA-256. Loader aliases matched their corresponding versioned libraries.
- Windows dependencies and Linux `ldd` resolution were checked. Both macOS architectures have the correct Mach-O CPU type, load TBB through `@rpath/libtbb.12.dylib`, and retain Embree's `@loader_path` search path.
- `dotnet aardpack src/Aardvark.Embree.sln --notag` produced `bin/pack/Aardvark.Embree.0.5.0.nupkg`; no publication was performed.
- Fresh package consumers outside the repository passed native version, triangle intersection, and occlusion checks on Windows and Linux with repository library-path variables unset.
- Fault-injection checks confirmed that a printed passing summary cannot override a nonzero main-suite or diagnostic-suite exit code. Missing TRX, missing coverage, and zero executed tests also fail the runner; a valid successful fixture passes.

## Independent review and remaining limits

A separate agent completed the independent review of native layouts, signatures, callback lifetimes, distribution hashes, aliases, the built NuGet package, CI handling, and documentation. Findings concerning callback signatures and lifetimes, probe output handling, coverage exclusions, skip counting, and misleading historical explanations were corrected. The final review reported **no blocking findings remaining**.

macOS runtime results remain pending its existing CI runners. The development environment cannot execute macOS binaries. Existing restore warnings concerning the unchanged ImageSharp test dependency were observed; managed dependencies were retained as planned.
