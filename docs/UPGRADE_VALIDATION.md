# Embree 4.5.0 upgrade validation

Validation recorded on December 2, 2026 for Aardvark.Embree 0.5.0.

## Publication

The release code was merged by fast-forward at `ed02b8c`; tag [0.5.0](https://github.com/aardvark-community/Aardvark.Embree/releases/tag/0.5.0) still points to that commit. The first publishing run created the GitHub release and uploaded GitHub Packages, but NuGet.org rejected the stored API key with HTTP 403.

The authentication follow-up was independently reviewed and merged by fast-forward at `66b8904`. The [Trusted Publishing run](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46968665177) succeeded: `NuGet/login@v1` exchanged a GitHub OIDC token for a temporary credential, and NuGet.org accepted the upload with HTTP 201. The configured NuGet policy authorizes `publish.yml` in this repository for `Aardvark.Embree`. Future NuGet.org uploads use OIDC and the `NUGET_USER` repository variable rather than a stored NuGet API key.

The retry reused the original GitHub release asset, whose SHA-256 is `6585c756bd8c196c7e3468c0722e127ad765f3c6dae59c75df9558e985d2ab3b`; the existing tag and release asset were preserved. After NuGet completed validation/indexing, [0.5.0](https://www.nuget.org/packages/Aardvark.Embree/0.5.0) was downloaded directly from NuGet.org. The isolated Windows consumer passed package metadata/dependency checks, Embree 4.5.0, triangle intersection and occlusion, and SHA-256 comparison of all 21 native files. The consumer used a fresh package cache outside the repository and cleared native library-path variables.

## Constructor cleanup and packaging follow-up

All four platform workflows passed on cleanup commit [ac337f7](https://github.com/aardvark-community/Aardvark.Embree/commit/ac337f7): [Windows](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46931410000), [Linux](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46931409974), [macOS x64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46931409958), and [macOS ARM64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46931409984). Their downloaded TRX/coverage artifacts and build logs were inspected. Builds have zero warnings/errors; tests have zero failures/skips. The later commit ddbdc6f changes only the packaging workflow's feature-push trigger.

| Environment | Main tests | Diagnostics | Managed lines | Managed branches |
| --- | --- | --- | --- | --- |
| Windows x64 | 1,288 passed | 5 passed | 2,682 / 3,277 (81.84%) | 518 / 756 (68.51%) |
| Linux x64 | 1,288 passed | 5 passed | 2,682 / 3,277 (81.84%) | 518 / 756 (68.51%) |
| macOS x64 | 1,288 passed | 5 passed | 2,683 / 3,277 (81.87%) | 518 / 756 (68.51%) |
| macOS ARM64 | 1,269 passed; same 19 existing exclusions | 5 passed | 2,679 / 3,277 (81.75%) | 518 / 756 (68.51%) |

Diagnostics still return early on Windows/Linux. Windows local Debug also passed the full suites, and all 40 cleanup cases passed in Release. The initial 29 regression cases all failed before rollback was implemented. The expanded matrix covers every allocating constructor family, including borrowed buffers, both instance-array constructors, motion blur, point and curve geometries, user-data handles, scenes, buffers, devices and BVHs. Faults run only at managed checkpoints, after ownership has been stored. Native release calls are counted through an internal observer scoped to the current execution context; no process-memory estimates are used. Natural memory-pinning and native setup failures are also covered.

A local Release build produced the package with zero warnings and errors. Packaging also passed locally with `NoDefaultCurrentDirectoryInExePath=1`. The artifact-only [package validation run](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46931741935) passed all three jobs: Windows packaging with that environment setting and isolated Windows/Linux consumers of the resulting artifact. Both consumers verified package identity/dependencies, Embree 4.5.0, triangle intersection and occlusion, and SHA-256 for all 21 embedded native files. Each uses a fresh package cache outside the repository, exact-source mapping to the built package, and cleared library-path variables. Publication followed these checks, as recorded above.

`scripts/Pack.ps1` builds with `dotnet build` and packages with `aardpack --skip-build --notag --no-release` by default, with `GITHUB_TOKEN` removed during the operation. This bypasses FAKE's PATH modification. The publishing workflow explicitly enables release creation; no merge or publication was performed during validation.

An independent read-only review found two additional ownership issues during implementation: motion-blur list growth after buffer creation and concurrent user-data disposal. Both were fixed (preallocated list capacity and serialized handle cleanup). The final review found no remaining blockers in rollback, ownership, subclass safety, or packaging/publication gates.

## Earlier upgrade validation

All four GitHub Actions pull-request workflows passed for commit [d09d680](https://github.com/aardvark-community/Aardvark.Embree/commit/d09d680), which contains the fixes from the PR review and builds with the .NET 10 SDK (10.0.404 on every runner): [Windows](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46909356254), [Linux](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46909356840), [macOS x64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46909356357), and [macOS ARM64](https://github.com/aardvark-community/Aardvark.Embree/actions/runs/46909356098). Their downloaded TRX and coverage artifacts were inspected, and the build logs contain no compiler, MSBuild or NuGet warnings. No test run logged an Embree error; `Device.CheckError` throws for every Embree error.

## Executed checks

| Environment | Main suite | Diagnostic suite | Native contract |
| --- | --- | --- | --- |
| Windows x64, .NET 10 (local and CI) | 1,248 passed, 0 skips, 0 failures | 5 passed | 34 structures matched MSVC in both directions; every `[DllImport]` resolved |
| Linux x64, .NET 10 (CI) | 1,248 passed, 0 skips, 0 failures | 5 passed | 34 structures matched GCC in both directions; every `[DllImport]` resolved |
| macOS 15 x64, .NET 10 (CI) | 1,248 passed, 0 skips, 0 failures | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |
| macOS 15 ARM64, .NET 10 (CI) | 1,229 passed, 0 skips, 0 failures; 19 cases excluded by existing filters | 5 passed | 34 structures matched Apple Clang in both directions; every `[DllImport]` resolved |

"Both directions" means every public managed field offset equals the native `offsetof`, and every native field lies inside a public managed field. No test is skipped. `DirectPInvoke_InstanceArray_SetSharedBuffer`, previously skipped as crashing on Linux, passes on all four platforms; the crash came from a shared transform buffer that was not 16-byte aligned (see below).

The five diagnostic tests return early on non-macOS platforms, so their passing status on Windows and Linux does not validate their macOS-specific paths. Both macOS jobs passed them. No new test exclusions were added; the existing macOS ARM64 `Infinite` and `FlatBSpline` filters excluded 19 cases.

The Windows Release build of commit ce28dd2 passed all 86 focused native-contract, export and native-write checks (`StructSizeValidationTests`, `NativeExportTests`, `NativeWriteBoundaryTests`); those test classes are unchanged since. At commit d09d680, all eight examples in `Aardvark.Embree.Examples` ran without an exception on Windows.

## Measured managed coverage

| Platform | Lines covered | Branches covered |
| --- | --- | --- |
| Windows x64 | 2,346 / 2,976 (78.83%) | 456 / 704 (64.77%) |
| Linux x64 | 2,346 / 2,976 (78.83%) | 456 / 704 (64.77%) |
| macOS x64 | 2,347 / 2,976 (78.86%) | 456 / 704 (64.77%) |
| macOS ARM64 | 2,343 / 2,976 (78.72%) | 456 / 704 (64.77%) |

The collector includes `Aardvark.Embree` and excludes `GeneratedCodeAttribute`. Compiler-generated lambda bodies are not excluded by configuration. Native Embree/TBB code is not instrumented. These are measured baselines, not a 100% coverage claim.

Branch coverage read 467 / 704 with the .NET 8 SDK and coverlet 6. On Windows, the same 1,248 tests on that toolchain also cover 467, so deleting `RenderSimpleTests` cost no coverage. The .NET 10 toolchain counts 11 fewer branches, and none of them is ever executed: 10 are the `disposing == false` paths of `Dispose(bool)`, which no caller takes, and one is `TriangleGeometry.cs:409`, where `timeStep` is never 0.

CI artifacts are attached to the linked runs as `test-results-windows-x64`, `test-results-linux-x64`, `test-results-macos-x64`, and `test-results-macos-arm64`. Result totals and skip names come from their TRX files.

## Packaging and CI behavior

Repeated on Windows, each from a fresh worktree after `dotnet paket restore`, with `dotnet aardpack src/Aardvark.Embree.sln --notag`:
- **Commit 0feec4f content** (.NET 10 SDK, aardpack 2.0.7): the Release build had 0 warnings and 0 errors and produced `bin/pack/Aardvark.Embree.0.5.0.nupkg` with dependency `Aardvark.Base [5.3.28,5.4.0)` and the current release notes. All 21 files in the embedded `native.zip` matched the repository binaries by SHA-256.
- **Commit d09d680**: the same result, with the same dependency.
- No publication was performed.
- **Workflows not run:**
  - `publish.yml` runs only on pushes to `master` or `embree4`. It also installs .NET 8, because aardpack 2.0.7 is a `net8.0` tool with `rollForward: false`.
  - `macos-intel-diagnostics.yml` runs only on manual dispatch; its action versions were updated.

aardpack 2.0.6 and 2.0.7 can start their build with an empty first `PATH` entry. FAKE 6.1.3, embedded in aardpack 2.0.7, uses the first `dotnet.exe` whose installation has a folder `sdk/<global.json version>`, checked with `Directory.Exists`. When no such folder exists, FAKE falls back to the bare `dotnet.exe` and prepends that file's empty directory. In shells that set `NoDefaultCurrentDirectoryInExePath=1`, cmd.exe then cannot resolve any command name, and the build's `dotnet paket restore` fails with exit code 9009. Measured on Windows with that variable set:

| `global.json` version | Installed SDK folders | aardpack ran | Result |
| --- | --- | --- | --- |
| `8.0.0` | none named `8.0.0` | bare `dotnet.exe` | exit 9009 |
| `10.0.101` | none named `10.0.101` | bare `dotnet.exe` | exit 9009 |
| `10.0.100` (committed) | `10.0.100`: an empty folder left by an uninstalled SDK, not listed by `dotnet --list-sdks` | full path | packed |
| `10.0.404` | `10.0.404` | full path | packed |

With the committed `10.0.100`, the build avoided the fallback on this machine only because of that empty folder. On a machine without an `sdk/10.0.100` folder, it falls back. Unset the variable before running aardpack; a fix is proposed in [aardvark.build#8](https://github.com/aardvark-platform/aardvark.build/pull/8).

The native binaries and headers are unchanged since commit [9e614b3](https://github.com/aardvark-community/Aardvark.Embree/commit/9e614b3901c528c61a304c7f43ecf36b729fcb40) (`git diff 9e614b3..d09d680 -- libs include` is empty). The following checks were performed at that commit and were not repeated:

- All four downloaded CPU distributions matched their published SHA-256 digests; see [native provenance](NATIVE_DEPENDENCIES.md).
- Loader aliases matched their corresponding versioned libraries.
- Windows dependencies and Linux `ldd` resolution were checked. Both macOS architectures have the correct Mach-O CPU type, load TBB through `@rpath/libtbb.12.dylib`, and retain Embree's `@loader_path` search path.
- Fresh package consumers outside the repository passed native version, triangle intersection, and occlusion checks on Windows and Linux with repository library-path variables unset.
- Fault-injection checks confirmed that a printed passing summary cannot override a nonzero main-suite or diagnostic-suite exit code. Missing TRX, missing coverage, and zero executed tests also fail the runner; a valid successful fixture passes.

Dependency changes:
- **ImageSharp removed.** Restore no longer reports its NU1902/NU1903 vulnerability warnings.
- **`RenderSimpleTests` and Aardvark.SceneGraph removed**, along with the 37 packages only it pulled in.
- **Toolchain.** The .NET 10 SDK and paket 12.0.0 replace the .NET 8 SDK and paket 9.0.2.
- **Aardvark.Base 5.3.28.** Its System.* dependencies are held at 10.0.15. The test projects get Aardvark.Base through the library and use the framework's System.* assemblies.

No project resolves an 11.x package.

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
- **Custom subclass failures.** Built-in constructors now roll back acquired resources on failure, without calling subclass disposal overrides. A custom subclass must handle a failure in its own constructor body. The library has no finalizers; callers must dispose successfully constructed objects.

Merging and publication remain separate from this validation.
