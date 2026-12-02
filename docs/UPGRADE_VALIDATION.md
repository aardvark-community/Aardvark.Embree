# Embree 4.5.0 upgrade validation

Validation recorded on December 2, 2026 for Aardvark.Embree 0.5.0.

All four GitHub Actions workflows passed for implementation commit [4008903](https://github.com/aardvark-community/Aardvark.Embree/commit/40089034e4f2dacef11fc54d808635aa2ea0bf82): [Windows](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46844503554), [Linux](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46844503053), [macOS x64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46844503283), and [macOS ARM64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46844503250). Their downloaded TRX and coverage artifacts were inspected.

## Executed checks

| Environment | Main suite | Diagnostic suite | Native contract |
| --- | --- | --- | --- |
| Windows x64, .NET 8 (local and CI) | 1,189 passed, 11 existing skips, 0 failures | 5 passed | 32 structures and public offsets matched MSVC |
| Linux x64, .NET 8 (local WSL and CI) | 1,189 passed, 11 existing skips, 0 failures | 5 passed | 32 structures and public offsets matched GCC |
| macOS 15 x64, .NET 8 (CI) | 1,189 passed, 11 existing skips, 0 failures | 5 passed | 32 structures and public offsets matched Apple Clang |
| macOS 15 ARM64, .NET 8 (CI) | 1,170 passed, 11 existing skips, 0 failures; 19 cases excluded by existing filters | 5 passed | 32 structures and public offsets matched Apple Clang |

The five diagnostic tests return early on non-macOS platforms; their passing status on Windows/Linux does not validate their macOS-specific paths. Both macOS jobs executed those paths successfully. The scalar/packet guard tests and contract tests passed on all four platforms. CI logs confirmed AMD64 and ARM64 test processes on the respective macOS runners.

All platform runs completed without the historical crash-diagnostic workaround. This is an observation, not proof of the cause of earlier crashes. No new test exclusions were added. The existing macOS ARM64 `Infinite` and `FlatBSpline` filters excluded 19 cases in that run.

The release build also passed all 46 focused native-contract, native-write, context, flag, and runtime-version checks on Windows. The guard cases cover scalar and packet intersections, instance-array primitive IDs, regular and array instance point-query contexts, per-lane query user pointers, quaternion pointer passing, and argument filters across a collection.

## Measured managed coverage

| Platform | Lines covered | Branches covered |
| --- | --- | --- |
| Windows x64 | 2,165 / 2,994 (72.31%) | 416 / 698 (59.59%) |
| Linux x64 | 2,165 / 2,994 (72.31%) | 416 / 698 (59.59%) |
| macOS x64 | 2,166 / 2,994 (72.34%) | 416 / 698 (59.59%) |
| macOS ARM64 | 2,162 / 2,994 (72.21%) | 416 / 698 (59.59%) |

The collector includes `Aardvark.Embree` and excludes `GeneratedCodeAttribute`. Compiler-generated lambda bodies are not excluded by configuration. Native Embree/TBB code is not instrumented. These are measured baselines, not a 100% coverage claim.

Local TRX and Cobertura artifacts are under `TestResults/windows-final` and `TestResults/linux-ci`. CI artifacts are attached to the linked runs as `test-results-windows-x64`, `test-results-linux-x64`, `test-results-macos-x64`, and `test-results-macos-arm64`. Result totals and skip names come from their TRX files.

## Packaging and CI behavior

- All four downloaded CPU distributions matched their published SHA-256 digests; see [native provenance](NATIVE_DEPENDENCIES.md).
- All 21 embedded native files matched the repository binaries by SHA-256. Loader aliases matched their corresponding versioned libraries.
- Windows dependencies and Linux `ldd` resolution were checked. Both macOS architectures have the correct Mach-O CPU type, load TBB through `@rpath/libtbb.12.dylib`, and retain Embree's `@loader_path` search path.
- `dotnet aardpack src/Aardvark.Embree.sln --notag` produced `bin/pack/Aardvark.Embree.0.5.0.nupkg`; no publication was performed.
- Fresh package consumers outside the repository passed native version, triangle intersection, and occlusion checks on Windows and Linux with repository library-path variables unset.
- Fault-injection checks confirmed that a printed passing summary cannot override a nonzero main-suite or diagnostic-suite exit code. Missing TRX, missing coverage, and zero executed tests also fail the runner; a valid successful fixture passes.

## Independent review and remaining limits

A separate agent completed the independent review of native layouts, signatures, callback lifetimes, distribution hashes, aliases, the built NuGet package, CI handling, and documentation. Findings concerning callback signatures and lifetimes, probe output handling, coverage exclusions, skip counting, and misleading historical explanations were corrected. The final review reported **no blocking findings remaining**.

The existing skips and macOS ARM64 filters remain validation limits and are reported above. Existing restore warnings concerning the unchanged ImageSharp test dependency were observed; managed dependencies were retained as planned. Merging and publication remain separate from this validation task.
