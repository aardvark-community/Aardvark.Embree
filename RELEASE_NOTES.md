### 0.5.0
- release resources when built-in constructors fail, preserve borrowed resources and original exceptions, and make UserGeometry user-data disposal idempotent
- validate Release packaging and isolated Windows/Linux package consumers in CI; build directly before aardpack to avoid FAKE's empty PATH entry
- upgrade bundled CPU libraries and headers to Embree 4.5.0 on Windows x64, Linux x64, and macOS x64/ARM64
- correct public interop layouts, ray flags, callback marshaling, and pointer-based signatures; direct P/Invoke callers must rebuild and follow the migration guide
- verify managed layouts against a compiled native probe in both directions and exercise native writes with guarded buffers
- remove bindings without a native export: rtcSetGeometryCollideCallback, Collision.SetGeometryCollisionCallback, rtcSetGeometryTransform2 and helpers, rtcFilterIntersection, rtcFilterOcclusion; a test resolves every remaining DllImport
- fix rtcInterpolateN (RTCInterpolateNArguments), rtcInvoke*FilterFromGeometry (callback argument pointers) and rtcSetGeometryTransformQuaternion (validated 16-byte aligned pointer)
- GetClosestPoint supports InstanceGeometry and InstanceArray of triangle meshes, honours maxRadius, and reports InstanceId/InstancePrimitiveId
- RayHit reports InstancePrimitiveId; InstanceGeometry enables argument filters inside its scene
- Scene.Collide accepts only user geometry, rejects uncommitted scenes, serializes callbacks (results were lost under Embree's parallel traversal) and rethrows callback exceptions; collision tests enabled
- Device.CheckError throws for every Embree error instead of logging InvalidArgument/InvalidOperation; Scene.Bounds throws for uncommitted scenes
- geometry constructors over existing buffers take element offsets, validate ranges, apply the offset in updates, and leave buffers owned by the caller
- InstanceArray.SetSharedTransformBuffer validates 16-byte alignment (misaligned shared transform buffers crashed on Linux); the shared-buffer diagnostic is no longer skipped
- remove the ImageSharp test dependency (NU1902/NU1903 vulnerability warnings); build executable projects into separate output directories
- remove the RenderSimple test and its Aardvark.SceneGraph test dependency
- build with the .NET 10 SDK; tests and examples target net10.0, the library stays netstandard2.0
- update Aardvark.Base to 5.3.28 (the package's minimum), paket to 12.0.0, xunit.runner.visualstudio, coverlet.collector, Microsoft.NET.Test.Sdk and the GitHub Actions; Aardvark.Base's System.* dependencies stay on 10.x
- enforce test exit codes in CI and publish test results and measured managed coverage
- align version, migration, testing, README and native dependency documentation with the code

### 0.4.2
- enforce Embree alignment requirements across ray/hit, point query, and BVH APIs
- add alignment validation helpers and tests
- document direct P/Invoke alignment requirements

### 0.4.1
- harden native callback lifetimes by retaining delegates on Device
- validate update buffer sizes for geometry update APIs
- fix motion blur and subdivision crease buffer ownership to prevent leaks
- restrict GetClosestPoint to TriangleGeometry and clarify behavior
- add tests covering new validation and error paths
- add debugging methodology doc referenced by diagnostics
- add explicit disposed checks for collision helpers

### 0.4.0
- release version 0.4.0

### 0.4.0-prerelease0001
- upgraded from Embree 3.x to Embree 4.4.0
- added full API support
- supported platforms: windows, linux, macos

### 0.3.7
- various cleanups

### 0.3.6
- EmbreeBuffer is now generic and takes ReadOnlyMemory<T>
- TriangleGeometry now takes ReadOnlyMemory instead of Arrays

### 0.3.5
- GetClosestPoint now also returns barycentric coordinates UV

### 0.3.4
- Scene.GetClosestPoint(V3f queryPoint)

### 0.3.3
- updated tools and packages
- fixed CA* messages (VS22)

### 0.3.2
- updated to Aardvark 5.3

### 0.3.2-prerelease0001
- updated to Aardvark 5.3 (prerelease)
 
### 0.3.1
- added native Linux binaries

### 0.3.0
- updated to Aardvark 5.2

### 0.2.0
- updated to Embree 3.12.2
- updated to Aardvark 5.1
- changed Intersect/Occluded input arguments to float

### 0.1.0
- initial
