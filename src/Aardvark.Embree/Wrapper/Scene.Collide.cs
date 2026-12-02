using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;

namespace Aardvark.Embree;

public partial class Scene
{
    /// <summary>
    /// Result of a collision query between two geometries.
    /// </summary>
    public readonly struct CollisionResult
    {
        /// <summary>Geometry ID in first scene</summary>
        public readonly uint GeometryId0;
        /// <summary>Primitive ID in first geometry</summary>
        public readonly uint PrimitiveId0;
        /// <summary>Geometry ID in second scene</summary>
        public readonly uint GeometryId1;
        /// <summary>Primitive ID in second geometry</summary>
        public readonly uint PrimitiveId1;

        /// <summary>
        /// Creates a new collision result.
        /// </summary>
        public CollisionResult(uint geomId0, uint primId0, uint geomId1, uint primId1)
        {
            GeometryId0 = geomId0;
            PrimitiveId0 = primId0;
            GeometryId1 = geomId1;
            PrimitiveId1 = primId1;
        }
    }

    /// <summary>
    /// Collects the candidate primitive pairs between this scene and another scene (Embree <c>rtcCollide</c>).
    /// </summary>
    /// <param name="otherScene">The other scene to test collision against</param>
    /// <returns>Candidate pairs; ID 0 refers to this scene, ID 1 to <paramref name="otherScene"/>.</returns>
    /// <remarks>See <see cref="Collide(Scene, Action{CollisionResult})"/> for requirements and pair semantics.</remarks>
    /// <exception cref="NotSupportedException">A scene contains geometry other than <see cref="UserGeometry"/>.</exception>
    /// <exception cref="InvalidOperationException">Embree reported an error, e.g. this scene is not committed.</exception>
    public List<CollisionResult> Collide(Scene otherScene)
    {
        var results = new List<CollisionResult>();
        Collide(otherScene, results.Add);
        return results;
    }

    /// <summary>
    /// Invokes a callback for each candidate primitive pair between this scene and another scene (Embree <c>rtcCollide</c>).
    /// </summary>
    /// <param name="otherScene">The other scene to test collision against</param>
    /// <param name="callback">Callback invoked for each candidate pair; ID 0 refers to this scene, ID 1 to <paramref name="otherScene"/>.</param>
    /// <remarks>
    /// <para>
    /// Both scenes must be committed and contain only <see cref="UserGeometry"/>; Embree supports no other geometry type here.
    /// A scene without enabled primitives yields no pairs.
    /// </para>
    /// <para>
    /// Pairs are candidates from a traversal of both BVHs on primitive bounds. With <see cref="RTCBuildQuality.Medium"/> and
    /// <see cref="RTCBuildQuality.High"/> they are exactly the pairs whose bounds overlap or touch. <see cref="RTCBuildQuality.Low"/>
    /// reports every such pair but may add pairs whose bounds are disjoint, and so may a collision of two scenes holding one
    /// primitive each. Test the primitives themselves in the callback if exact contact matters.
    /// </para>
    /// <para>
    /// Colliding a scene with itself reports every pair of distinct overlapping primitives in both orders and never pairs
    /// a primitive with itself.
    /// </para>
    /// <para>
    /// Embree traverses on its worker threads, so the callback runs on those threads. Invocations are serialized: the callback
    /// never runs concurrently with itself. If the callback throws, no further invocations happen and the first exception is
    /// rethrown after the traversal.
    /// </para>
    /// </remarks>
    /// <exception cref="NotSupportedException">A scene contains geometry other than <see cref="UserGeometry"/>.</exception>
    /// <exception cref="InvalidOperationException">Embree reported an error, e.g. this scene is not committed.</exception>
    public unsafe void Collide(Scene otherScene, Action<CollisionResult> callback)
    {
        ThrowIfDisposed();
        if (otherScene == null)
            throw new ArgumentNullException(nameof(otherScene));
        if (callback == null)
            throw new ArgumentNullException(nameof(callback));

        var unsupported = m_geometries.Values.Concat(otherScene.m_geometries.Values).FirstOrDefault(g => g is not UserGeometry);
        if (unsupported != null)
            throw new NotSupportedException($"Scene.Collide supports only UserGeometry (Embree rtcCollide); found {unsupported.GetType().Name}.");

        // Embree crashes when the second scene has no primitives and reports "scene not committed" for an empty first scene.
        if (Bounds.IsInvalid || otherScene.Bounds.IsInvalid)
            return;

        var gate = new object();
        Exception callbackException = null;
        RTCCollideFunc collide = (_, collisions, count) =>
        {
            lock (gate)
            {
                if (callbackException != null)
                    return;
                try
                {
                    for (uint i = 0; i < count; i++)
                        callback(new CollisionResult(collisions[i].geomID0, collisions[i].primID0, collisions[i].geomID1, collisions[i].primID1));
                }
                catch (Exception e)
                {
                    callbackException = e;
                }
            }
        };
        EmbreeAPI.rtcCollide(Handle, otherScene.Handle, Marshal.GetFunctionPointerForDelegate(collide), IntPtr.Zero);
        GC.KeepAlive(collide);

        var error = EmbreeAPI.rtcGetDeviceError(m_device.Handle);
        if (callbackException != null)
            ExceptionDispatchInfo.Capture(callbackException).Throw();
        if (error != RTCDeviceError.None)
            throw new InvalidOperationException($"[Embree] {error}: rtcCollide - {Marshal.PtrToStringAnsi(EmbreeAPI.rtcGetDeviceLastErrorMessage(m_device.Handle))}");
    }
}
