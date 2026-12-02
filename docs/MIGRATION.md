# Migration Guide

## Aardvark.Embree 0.4.x to 0.5.0

Version 0.5.0 updates the bundled CPU runtime from Embree 4.4.0 to 4.5.0 on all four supported platforms. Direct P/Invoke callers must rebuild because this release corrects existing binding mismatches; these fields were already present in native Embree 4.4.0. High-level changes are listed under [Wrapper behavior](#wrapper-behavior).

### Native layouts

The shipped configuration uses one instance level, instance arrays enabled, and minimum-width support disabled. Sizes below include native trailing padding.

| Type | Previous managed size | Correct size |
| --- | ---: | ---: |
| `RTCHit` | 32 | 48 |
| `RTCRayHit` | 80 | 96 |
| `RTCPointQuery` | 20 | 32 |
| `RTCPointQueryContext` | 136 | 144 |
| `RTCRayQueryContext` | 24 | 8 |
| `RTCPointQueryFunctionArguments` | 40 | 48 |

`RTCHit.instPrimID_0` identifies the element hit within an instance array. `RTCPointQueryContext` and `RTCRayQueryContext` also expose `instPrimID`. Point-query `instStackSize` moves from offset 132 to 136. Allocate buffers using the updated types and satisfy their alignment requirements; specifying a managed struct size does not align its address.

Initialize contexts with `EmbreeAPI.rtcInitRayQueryContext(ref context)` or `EmbreeAPI.rtcInitPointQueryContext(ref context)`. These mirror Embree's inline initialization of instance IDs and stack state.

`RTCRayQueryContext` now contains only instance tracking fields. Put flags and filter pointers in `RTCIntersectArguments` or `RTCOccludedArguments`. `None` and `Incoherent` both equal zero; `Coherent` is `1 << 16`. Set `InvokeArgumentFilter` when supplying an argument filter, and keep its delegate alive for the native call. The minimum-width feature is disabled in the distributed binaries.

### Signatures and callbacks

- Use the pointer-based `rtcPointQuery4/8/16` overloads, with an aligned validity-mask array, query and context pointers, and an array of per-lane user pointers. The unsafe by-value overloads have been removed.
- `rtcSetGeometryTransformQuaternion` takes an `RTCQuaternionDecomposition*`. Native declares the struct `RTC_ALIGN(16)`; a pointer that is not 16-byte aligned throws `InvalidOperationException` (`EmbreeMemory.ValidateQuaternionDecompositionAlignment`).
- `rtcInvokeIntersectFilterFromGeometry` and `rtcInvokeOccludedFilterFromGeometry` take the `RTCIntersectFunctionNArguments*` / `RTCOccludedFunctionNArguments*` pointer the callback received and an `RTCFilterFunctionNArguments*`. Embree reads internal fields behind the public arguments, so a copy must never be passed.
- `rtcInterpolateN` takes `ref RTCInterpolateNArguments`, matching native `rtcInterpolateN(const RTCInterpolateNArguments*)`; the previous 12-argument binding did not match the native signature. Outputs are in SOA layout.
- Collision callbacks receive a `uint` count, matching native `unsigned int`, rather than `UIntPtr`.
- Point-query, memory-monitor, and progress callbacks explicitly marshal C++ booleans as one byte. Apply the same convention to custom delegate declarations.

Point-query return values report whether a callback returned true, i.e. claimed to have reduced the query radius; a false return does not mean that no callback ran or no geometry was visited.

### Removed bindings

These declarations had no export in the Embree 4 runtime and threw `EntryPointNotFoundException` on every call:
- `EmbreeAPI.rtcSetGeometryCollideCallback` and `Collision.SetGeometryCollisionCallback`
- `EmbreeAPI.rtcSetGeometryTransform2` and its `float[]`, `RowMajor` and `ColumnMajor` helpers; use `rtcSetGeometryTransform` per time step
- `EmbreeAPI.rtcFilterIntersection` and `rtcFilterOcclusion`; use `rtcInvokeIntersectFilterFromGeometry` / `rtcInvokeOccludedFilterFromGeometry`

`NativeExportTests` resolves every remaining `[DllImport]` against the loaded runtime.

### Wrapper behavior

- Built-in constructors release their acquired native handles, owned buffers, internal scenes and user-data handles when setup fails. Caller-supplied resources remain owned by the caller. `UserGeometry.Dispose` can be called repeatedly, including concurrently, without freeing its user-data handle twice. Constructor rollback does not invoke subclass disposal overrides; custom subclasses remain responsible for failures in their own constructor bodies.

- `Scene.GetClosestPoint` supports `InstanceGeometry` of a `TriangleGeometry` and `InstanceArray` of scenes that contain only `TriangleGeometry`; instanced triangles are transformed to world space. `maxRadius` is a hard limit. Other geometry, and instances not attached through `Scene.AttachGeometry`, throw `NotSupportedException`.
- `Scene.ClosestPointInfo` adds `InstanceId` and `InstancePrimitiveId` (0xFFFFFFFF for geometry attached directly); its constructor takes both as additional arguments.
- `RayHit.InstancePrimitiveId` reports the element hit within an `InstanceArray`, for scalar and packet queries.
- `InstanceGeometry` always adds `RTCSceneFlags.ContextFilterFunction` to its internal scene. Embree requires the flag on every instanced scene; without it, packet queries skipped argument filters inside the instance.
- `Scene.Collide` accepts only geometry of type `RTCGeometryType.User`, which is all `rtcCollide` supports; other geometry throws `NotSupportedException` (triangle scenes previously crashed the process). An uncommitted scene throws `InvalidOperationException`; a scene without primitives yields no pairs. Results are candidate pairs from a bounds traversal. Embree invokes the callback from its worker threads; the wrapper now serializes invocations, which previously lost results. An exception thrown by the callback is rethrown after the traversal instead of being logged.
- `EmbreeGeometry.Type` exposes the native geometry type.
- `InstanceArray.SetSharedTransformBuffer` requires a 16-byte aligned pointer and throws `InvalidOperationException` otherwise (`EmbreeMemory.ValidateTransformBufferAlignment`). The Embree manual states 4-byte alignment for shared buffers, but Embree 4.5.0 crashed on Linux whenever the buffer was not 16-byte aligned (measured with pinned managed arrays). Use `NativeMemory.AlignedAlloc` for shared transform buffers.
- `Device.CheckError` returns `void` and throws for every Embree error: `ArgumentException` (InvalidArgument), `InvalidOperationException` (InvalidOperation, Unknown), `OutOfMemoryException`, `NotSupportedException` (UnsupportedCPU), `OperationCanceledException` (Cancelled). It previously logged InvalidArgument, InvalidOperation and Cancelled as warnings and returned `true`, so wrapper calls failed silently. `Scene.Bounds` throws `InvalidOperationException` for an uncommitted scene.
- Geometry constructors that take existing `EmbreeBuffer`s (`TriangleGeometry`, `QuadGeometry`, `GridGeometry`, `SphereGeometry`, `DiscGeometry`, `OrientedDiscGeometry`) take offsets in elements of the respective buffer; previously the units were mixed (bytes for some, elements for others, and one byte offset for both `OrientedDiscGeometry` buffers). A range outside the buffer throws `ArgumentOutOfRangeException`. Update methods and data pointers apply the offset. The buffers stay owned by the caller: disposing the geometry no longer disposes them, so several geometries can share one buffer. `EmbreeBuffer<T>.Count` reports the element count.

See [native dependencies](NATIVE_DEPENDENCIES.md) for runtime provenance and [test instructions](../src/Aardvark.Embree.Tests/README.md) for independent layout and coverage checks.

## Historical migration: Embree 3.x to Embree 4.x

Upgrade path from Aardvark.Embree 0.3.x (Embree 3.x) to 0.4.0+ (Embree 4.4.0).

## Overview

Breaking changes:
- `ClosestPointInfo.DistanceSquared` changed from `double` to `float`
- `rtcSetGeometryPrimitiveCount` removed
- Enum spelling corrections (Unknow→Unknown, InvaildOperation→InvalidOperation, etc.)
- `RTCRayQueryFlags.None` and `Incoherent` both have native value zero
- `GeometryInstance` removed; use `InstanceGeometry`

Features added in 0.4.0 (motion blur, ray packets, curves, points, grids, subdivision surfaces, interpolation) are documented with tested examples in the [README](../README.md).

---

## Breaking Changes

### 1. ClosestPointInfo Return Type Change

`GetClosestPoint` method return type changed.

#### Embree 3.x

```csharp
ClosestPointInfo GetClosestPoint(V3f point)

// ClosestPointInfo fields:
public struct ClosestPointInfo
{
    public bool IsValid;
    public V3f Point;
    public V2f UV;
    public double DistanceSquared;  // <-- DOUBLE (wrapper cast from float)
    public uint PrimID;
}
```

#### Embree 4.x

```csharp
ClosestPointInfo GetClosestPoint(V3f point, float maxRadius = float.PositiveInfinity)

// ClosestPointInfo fields:
public struct ClosestPointInfo
{
    public bool IsValid;
    public V3f Point;
    public V2f UV;
    public float DistanceSquared;  // <-- FLOAT (actual Embree precision)
    public uint GeomID;            // <-- NEW field
    public uint PrimID;
}
```

Embree computes with float precision internally. Embree 3 wrapper cast to double; Embree 4 exposes actual precision.

**Migration:**

```csharp
// Embree 3.x code (implicit conversion)
var result = scene.GetClosestPoint(queryPoint);
double distanceSquared = result.DistanceSquared;

// Embree 4.x code (explicit cast required)
var result = scene.GetClosestPoint(queryPoint);
double distanceSquared = (double)result.DistanceSquared;
```

No precision loss. Both versions compute with float (~7 decimal digits).

---

### 2. API Removals

#### rtcSetGeometryPrimitiveCount (REMOVED)

Function removed. Primitive count inferred from buffer sizes.

```csharp
// Embree 3.x (REMOVE THIS)
EmbreeAPI.rtcSetGeometryPrimitiveCount(geomHandle, triangleCount);

// Embree 4.x (automatic - no action needed)
// Primitive count inferred from buffer size: vertexCount / indicesPerPrimitive
```


---

### 3. Enum Spelling Corrections

Typos corrected:

#### RTCDeviceError

```csharp
// Embree 3.x (old)
RTCDeviceError.Unknow              // ❌ Typo
RTCDeviceError.InvaildOperation    // ❌ Typo

// Embree 4.x (corrected)
RTCDeviceError.Unknown             // ✅ Fixed
RTCDeviceError.InvalidOperation    // ✅ Fixed
```

#### RTCBufferType

```csharp
// Embree 3.x (old)
RTCBufferType.VertexAttirbute      // ❌ Typo

// Embree 4.x (corrected)
RTCBufferType.VertexAttribute      // ✅ Fixed
```

#### RTCGeometryType

```csharp
// Embree 3.x (old)
RTCGeometryType.NormalOrientedHermiteCuve   // ❌ Typo

// Embree 4.x (corrected)
RTCGeometryType.NormalOrientedHermiteCurve  // ✅ Fixed
```

Find/Replace:
- `Unknow` → `Unknown`
- `InvaildOperation` → `InvalidOperation`
- `VertexAttirbute` → `VertexAttribute`
- `NormalOrientedHermiteCuve` → `NormalOrientedHermiteCurve`

---

### 4. RTCIntersectArguments Structure Changes

Query argument structures changed.

#### Embree 3.x (Deprecated)

```csharp
// Embree 3.x used RTCIntersectContext (now obsolete)
var context = new RTCIntersectContext
{
    flags = RTCIntersectContextFlags.Incoherent,
    // ...
};
```

#### New Embree 4 API

```csharp
// Embree 4.x uses RTCIntersectArguments
var args = new RTCIntersectArguments
{
    flags = RTCRayQueryFlags.None,
    feature_mask = 0xFFFFFFFF,
    context = IntPtr.Zero,
    filter = IntPtr.Zero,
    intersect = IntPtr.Zero
};
```

High-level API (Scene.Intersect/Occluded): No action needed.
Low-level P/Invoke: Replace `RTCIntersectContext` with `RTCIntersectArguments`.

---

## Precision Considerations

Embree uses float precision exclusively. Double precision not supported (SIMD performance constraint).

Precision: ~7 decimal digits (±1e-7 relative error).

### Coordinate Offsetting for Double-Precision Applications

```csharp
// 1. Compute local origin (e.g., bounding box center)
var center = boundingBox.Center;  // V3d

// 2. Convert geometry to local coordinates (V3d → V3f)
var localVertices = new V3f[vertices.Length];
for (int i = 0; i < vertices.Length; i++)
    localVertices[i] = (V3f)(vertices[i] - center);

// 3. Build Embree scene with local coordinates
var geometry = new TriangleGeometry(device, localVertices, indices, RTCBuildQuality.High);
var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
scene.AttachGeometry(geometry);
scene.Commit();

// 4. Transform query rays to local space
var localOrigin = (V3f)(rayOrigin - center);
scene.Intersect(localOrigin, rayDirection, ref hit);

// 5. Transform results back to world space
var worldHitPoint = new V3d(hit.T * rayDirection + localOrigin) + center;
```

Required when geometry spans large coordinates (>1e6 units). Maintains ±1e-7 relative precision in local space.

Advanced techniques for extreme precision needs:
1. Hierarchical offsetting (partition world into chunks)
2. Double-precision post-processing (Embree for coarse query, refine with double)
3. Conservative BVH (enlarge boxes to prevent float ray-box miss)

---

## Migration Checklist

### Step 1: Update Package Reference

```xml
<!-- Update your .csproj -->
<PackageReference Include="Aardvark.Embree" Version="0.4.0" />
```

### Step 2: Fix GetClosestPoint Usage

```csharp
// Search for all GetClosestPoint calls
// If storing DistanceSquared in double, add explicit cast:
var result = scene.GetClosestPoint(queryPoint);
double distanceSquared = (double)result.DistanceSquared;  // Add cast
```

### Step 3: Remove Obsolete API Calls

```csharp
// ❌ Remove all calls to rtcSetGeometryPrimitiveCount
// (Search your codebase for "rtcSetGeometryPrimitiveCount")
```

### Step 4: Fix Enum Spelling

Run Find/Replace across your solution:
- [ ] `RTCDeviceError.Unknow` → `RTCDeviceError.Unknown`
- [ ] `RTCDeviceError.InvaildOperation` → `RTCDeviceError.InvalidOperation`
- [ ] `RTCBufferType.VertexAttirbute` → `RTCBufferType.VertexAttribute`
- [ ] `RTCGeometryType.NormalOrientedHermiteCuve` → `RTCGeometryType.NormalOrientedHermiteCurve`

### Step 5: Test All Ray Intersection Code Paths

Run your existing tests and verify:
- [ ] Ray intersections return correct results
- [ ] Instance geometries hit/miss detection works
- [ ] Occlusion queries produce expected results
- [ ] No regression in render output

---

## Troubleshooting

### Problem: "Unable to load DLL 'embree4'"

**Cause**: Native library initialization not called.

**Solution**: Add `Aardvark.Init()` at application startup:

```csharp
using Aardvark.Base;

// Call once before any Embree operations
Aardvark.Init();
```

### Problem: Compiler error "RTCDeviceError.Unknow does not exist"

**Cause**: Enum spelling corrections.

**Solution**: Update enum references:
- `Unknow` → `Unknown`
- `InvaildOperation` → `InvalidOperation`

### Problem: "rtcSetGeometryPrimitiveCount not found"

**Cause**: API removed in Embree 4.

**Solution**: Delete all calls to `rtcSetGeometryPrimitiveCount`. Primitive count is automatic.

---

## Getting Help

If you encounter issues during migration:

### Documentation
- [README](../README.md): API reference and examples
- [Debugging methodology](DEBUGGING_METHODOLOGY.md): troubleshooting native interop issues

### Examples
`src/Aardvark.Embree.Examples/Examples/`: basic ray tracing, geometry types, custom (user) geometry, instancing, interpolation, motion blur, advanced features, performance optimization.

### Issue Reporting
- GitHub Issues: https://github.com/aardvark-community/Aardvark.Embree/issues
- Include: OS, .NET version, code snippet, error message

### Common Resources
- Embree 4 API Documentation: https://www.embree.org/api.html
- Embree 4 Release Notes: https://github.com/embree/embree/releases/tag/v4.4.0

