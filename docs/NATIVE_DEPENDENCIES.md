# Native dependencies

Aardvark.Embree 0.5.0 bundles the official CPU distributions of [Embree 4.5.0](https://github.com/RenderKit/embree/releases/tag/v4.5.0), released November 17, 2026. Each platform uses the TBB libraries from its own distribution. GPU/SYCL runtimes are not included.

The downloaded archives were verified against the SHA-256 digests published on the GitHub release:

| Archive | SHA-256 |
| --- | --- |
| `embree-4.5.0.x64.windows.zip` | `06771c1463008e2fac2c9ae165902de302946f70b1b0fd21f91c55a4c88683f6` |
| `embree-4.5.0.x86_64.linux.tar.gz` | `b21b8062f30cef8d568225a5bda97119702d68fe4c458b8b0f517bda8c6bcf64` |
| `embree-4.5.0.x86_64.macosx.zip` | `23cc087bc744a7d3919e8a1b4be0343bc0adea283d7ce27c3d6ad86b9633bc07` |
| `embree-4.5.0.arm64.macosx.zip` | `3517a6a1bf643dad5539bf53a5eda3670083c33fa9766233f059f8e597d09353` |

## Configuration and files

All four distribution headers specify one instance level, instance arrays enabled, minimum-width support disabled, and SYCL disabled. The checked-in headers come from the Windows distribution. Platform CI compiles the native contract probe with the platform's C++ compiler.

Runtime files live under `libs/Native/Aardvark.Embree`, retaining the existing platform and architecture directories. Loader aliases are regular byte-for-byte copies of the corresponding versioned library, so extraction does not require symlink support.

- Windows: `embree4.dll`, `tbb12.dll`, and `tbbmalloc.dll`.
- Linux: `libembree4.so.4` and its `.so` alias; `libtbb.so.12.17` and `libtbbmalloc.so.2.17` with their versioned and unversioned aliases.
- macOS: `libembree4.4.dylib` and its unversioned alias; `libtbb.12.17.dylib` with `.12.dylib` and unversioned aliases. The upstream Embree ABI filename remains `.4.4.dylib` even though the runtime version is 4.5.0.

The Aardvark build target embeds these files in the managed assembly as `native.zip`. Rebuild with `-p:AardvarkBuildForceNativeRepack=true` after replacing binaries. `Aardvark.Init()` extracts the platform files and registers the loader; a fresh consumer must report `Device.Version == new Version(4, 5, 0)`.

## Verification

The test-project build requires CMake and a C++ compiler. Its `NativeContract` probe obtains native sizes and offsets from the release headers. Managed tests compare those values with the bindings and check actual native writes using guarded buffers. This is separate from managed line and branch coverage.

The vendored upstream manual and tutorial instructions describe upstream capabilities, including SYCL. Their presence does not indicate GPU support in this .NET wrapper. Historical release notes retain their original version references.
