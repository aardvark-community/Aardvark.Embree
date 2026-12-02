using Aardvark.Base;
using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Aardvark.Embree;

public unsafe partial class Scene
{
    /// <summary>
    /// Result of a closest point query on the scene.
    /// </summary>
    public readonly struct ClosestPointInfo
    {
        /// <summary>Whether a valid point was found within the query radius</summary>
        public readonly bool IsValid;
        /// <summary>The closest point on the geometry surface in world space</summary>
        public readonly V3f Point;
        /// <summary>Barycentric UV coordinates on the primitive</summary>
        public readonly V2f UV;
        /// <summary>Squared distance from query point to surface point</summary>
        public readonly float DistanceSquared;
        /// <summary>Geometry ID of the closest primitive; for instanced hits, the ID within the instanced scene</summary>
        public readonly uint GeomID;
        /// <summary>Primitive ID within the geometry</summary>
        public readonly uint PrimID;
        /// <summary>Geometry ID of the instance in the queried scene; 0xFFFFFFFF for geometry attached directly</summary>
        public readonly uint InstanceId;
        /// <summary>Index of the element within an <see cref="InstanceArray"/>; 0 for an <see cref="InstanceGeometry"/>; 0xFFFFFFFF for geometry attached directly</summary>
        public readonly uint InstancePrimitiveId;

        /// <summary>
        /// Creates a new closest point result.
        /// </summary>
        public ClosestPointInfo(bool isValid, in V3f p, in V2f uv, float d2, uint gid, uint pid, uint instanceId, uint instancePrimitiveId)
            => (IsValid, Point, UV, DistanceSquared, GeomID, PrimID, InstanceId, InstancePrimitiveId)
                = (isValid, p, uv, d2, gid, pid, instanceId, instancePrimitiveId);
    }

    /// <summary>
    /// Finds the closest point on any geometry in the scene to a query point.
    /// </summary>
    /// <param name="queryPoint">The query point in world space</param>
    /// <param name="maxRadius">Maximum search radius in world space (default: infinite)</param>
    /// <returns>Information about the closest point, or invalid result if no point found within radius</returns>
    /// <remarks>
    /// Supported geometry: <see cref="TriangleGeometry"/> attached directly, <see cref="InstanceGeometry"/> of a
    /// <see cref="TriangleGeometry"/>, and <see cref="InstanceArray"/> whose scenes contain only <see cref="TriangleGeometry"/>.
    /// Instanced triangles are transformed to world space, so distances stay exact under non-uniform instance scales.
    /// </remarks>
    /// <exception cref="NotSupportedException">The scene contains other geometry, or an instance that was not attached through <see cref="AttachGeometry"/>.</exception>
    public ClosestPointInfo GetClosestPoint(V3f queryPoint, float maxRadius = float.PositiveInfinity)
    {
        EnsureClosestPointSupportedGeometries();
        // prepare query (time=0)
        var q = new RTCPointQuery()
        {
            p = queryPoint,
            time = 0f,
            radius = float.IsPositiveInfinity(maxRadius) ? 1e30f : maxRadius
        };

        const int alignment = 16;
        var queryBuffer = stackalloc byte[sizeof(RTCPointQuery) + (alignment - 1)];
        var contextBuffer = stackalloc byte[sizeof(RTCPointQueryContext) + (alignment - 1)];

        RTCPointQuery* pq = (RTCPointQuery*)(((long)(queryBuffer) + (alignment - 1)) & ~(alignment - 1));
        RTCPointQueryContext* ctx = (RTCPointQueryContext*)(((long)(contextBuffer) + (alignment - 1)) & ~(alignment - 1));

        *pq = q;
        EmbreeAPI.rtcInitPointQueryContext(ref *ctx);

        EmbreeMemory.ValidatePointQueryAlignment((IntPtr)pq, "Scene.GetClosestPoint");
        EmbreeMemory.ValidatePointQueryContextAlignment((IntPtr)ctx, "Scene.GetClosestPoint");

        var state = new NearestState(this, queryPoint, maxRadius);
        var gch = GCHandle.Alloc(state, GCHandleType.Normal);

        // Create callback delegate and pin it to prevent GC during native call
        var callback = new RTCPointQueryFunction(NearestCallback);
        var callbackHandle = GCHandle.Alloc(callback, GCHandleType.Normal);

        try
        {
            EmbreeAPI.rtcPointQuery(Handle, pq, ctx, Marshal.GetFunctionPointerForDelegate(callback), (IntPtr)gch);
        }
        finally
        {
            callbackHandle.Free();
            gch.Free();
        }
        state.Error?.Throw();
        return state.ToResult();
    }

    private void EnsureClosestPointSupportedGeometries()
    {
        foreach (var geometry in m_geometries.Values)
        {
            var supported = geometry switch
            {
                TriangleGeometry => true,
                InstanceGeometry instance => instance.InstancedGeometry is TriangleGeometry,
                InstanceArray array => array.Scenes.All(s => s.m_geometries.Values.All(g => g is TriangleGeometry)),
                _ => false,
            };
            if (!supported)
                throw new NotSupportedException("GetClosestPoint supports TriangleGeometry attached directly, InstanceGeometry of a TriangleGeometry, " +
                    $"and InstanceArray of scenes that contain only TriangleGeometry. Unsupported geometry: {geometry.GetType().Name}.");
        }
    }

    // --------- per-query scratch ------------
    private sealed class NearestState(Scene scene, V3f q, float maxRadius)
    {
        public readonly Scene Scene = scene;
        public readonly IntPtr SceneHandle = scene.Handle;
        public readonly V3f Query = q;
        public readonly float MaxDistSq = maxRadius * maxRadius;
        public float BestDistSq = float.PositiveInfinity;
        public V3f BestPoint;
        public V2f BestUV;
        public uint GeomID = RTC_INVALID_GEOMETRY_ID, PrimID = RTC_INVALID_GEOMETRY_ID;
        public uint InstanceId = RTC_INVALID_GEOMETRY_ID, InstancePrimitiveId = RTC_INVALID_GEOMETRY_ID;
        public ExceptionDispatchInfo Error;

        public ClosestPointInfo ToResult()
            => new(!float.IsPositiveInfinity(BestDistSq), BestPoint, BestUV, BestDistSq, GeomID, PrimID, InstanceId, InstancePrimitiveId);
    }

    // --------- Embree callback ------------
    private static bool NearestCallback(ref RTCPointQueryFunctionArguments a)
    {
        var st = (NearestState)GCHandle.FromIntPtr(a.userPtr).Target;
        try
        {
            var ctx = (RTCPointQueryContext*)a.context;
            var instanced = ctx->instStackSize > 0;
            IntPtr g;
            if (!instanced)
                g = EmbreeAPI.rtcGetGeometry(st.SceneHandle, a.geomID);
            else if (!st.Scene.m_geometries.TryGetValue(ctx->instID, out var instance))
                throw new NotSupportedException($"GetClosestPoint reached instance {ctx->instID}, which was not attached through Scene.AttachGeometry.");
            else if (instance is InstanceGeometry single)
                g = single.InstancedGeometry.Handle;
            else
                g = ((InstanceArray)instance).SceneOf(ctx->instPrimID).GetGeometry(a.geomID).Handle;

            // TriangleGeometry layout: int32 index triplets, float3 vertices
            int* idx = (int*)EmbreeAPI.rtcGetGeometryBufferData(g, RTCBufferType.Index, 0);
            float* vtx = (float*)EmbreeAPI.rtcGetGeometryBufferData(g, RTCBufferType.Vertex, 0);
            if (idx == null || vtx == null) return false;

            int i0 = idx[a.primID * 3 + 0];
            int i1 = idx[a.primID * 3 + 1];
            int i2 = idx[a.primID * 3 + 2];
            var p0 = new V3f(vtx[i0 * 3 + 0], vtx[i0 * 3 + 1], vtx[i0 * 3 + 2]);
            var p1 = new V3f(vtx[i1 * 3 + 0], vtx[i1 * 3 + 1], vtx[i1 * 3 + 2]);
            var p2 = new V3f(vtx[i2 * 3 + 0], vtx[i2 * 3 + 1], vtx[i2 * 3 + 2]);

            if (instanced)
            {
                // Embree stores inst2world column-major; M44f is row-major.
                var inst2world = ctx->inst2world.Transposed;
                p0 = inst2world.TransformPos(p0);
                p1 = inst2world.TransformPos(p1);
                p2 = inst2world.TransformPos(p2);
            }

            // The query is in world space, so distance and radius are world space as well.
            // Embree also calls back for primitives outside the radius (e.g. all primitives of a root leaf).
            V3f cp = ClosestPointOnTriangle(st.Query, p0, p1, p2, out float d2, out float u, out float v);
            if (d2 >= st.BestDistSq || d2 > st.MaxDistSq) return false;

            st.BestDistSq = d2;
            st.BestPoint = cp;
            st.BestUV = new V2f(u, v);
            st.GeomID = a.geomID;
            st.PrimID = a.primID;
            st.InstanceId = instanced ? ctx->instID : RTC_INVALID_GEOMETRY_ID;
            st.InstancePrimitiveId = instanced ? ctx->instPrimID : RTC_INVALID_GEOMETRY_ID;

            ((RTCPointQuery*)a.query)->radius = d2.Sqrt();
            return true; // tell Embree to update traversal with the new radius
        }
        catch (Exception e)
        {
            // An exception must not unwind through Embree's native frames; GetClosestPoint rethrows it.
            st.Error ??= ExceptionDispatchInfo.Capture(e);
            return false;
        }
    }

    // Returns closest point + squared distance + (u,v) such that
    // q = a + u*(b - a) + v*(c - a).  (Note: barycentrics = (1-u-v, u, v))
    private static V3f ClosestPointOnTriangle(
        in V3f p, in V3f a, in V3f b, in V3f c,
        out float distSq, out float u, out float v)
    {
        var ab = b - a; var ac = c - a; var ap = p - a;
        float d1 = Vec.Dot(ab, ap);
        float d2 = Vec.Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) { distSq = ap.LengthSquared; u = 0f; v = 0f; return a; }

        var bp = p - b;
        float d3 = Vec.Dot(ab, bp);
        float d4 = Vec.Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) { distSq = bp.LengthSquared; u = 1f; v = 0f; return b; }

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            float t = d1 / (d1 - d3);          // along AB
            var q = a + t * ab;
            distSq = (p - q).LengthSquared;
            u = t; v = 0f;                      // q = a + u*ab
            return q;
        }

        var cp2 = p - c;
        float d5 = Vec.Dot(ab, cp2);
        float d6 = Vec.Dot(ac, cp2);
        if (d6 >= 0 && d5 <= d6) { distSq = cp2.LengthSquared; u = 0f; v = 1f; return c; }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            float t = d2 / (d2 - d6);          // along AC
            var q = a + t * ac;
            distSq = (p - q).LengthSquared;
            u = 0f; v = t;                      // q = a + v*ac
            return q;
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
        {
            float t = (d4 - d3) / ((d4 - d3) + (d5 - d6)); // along BC
            var q = b + t * (c - b);
            distSq = (p - q).LengthSquared;
            u = 1f - t; v = t;                 // since q = (1-t)B + tC = a + u*ab + v*ac
            return q;
        }

        // inside face
        float denom = 1.0f / (va + vb + vc);
        float uBary = vb * denom;   // weight of B
        float vBary = vc * denom;   // weight of C
        var inside = a + ab * uBary + ac * vBary;
        distSq = (p - inside).LengthSquared;
        u = uBary; v = vBary;       // exactly the requested (u,v)
        return inside;
    }

}
