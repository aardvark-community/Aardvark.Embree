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
    /// <exception cref="NotSupportedException">A scene contains geometry whose type is not <see cref="RTCGeometryType.User"/>.</exception>
    /// <exception cref="InvalidOperationException">Embree reported an error, e.g. a scene is not committed.</exception>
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
    /// Both scenes must be committed and contain only user geometry (<see cref="RTCGeometryType.User"/>, e.g. <see cref="UserGeometry"/>); Embree supports no other geometry type here.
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
    /// Embree traverses on its worker threads, so the callback runs on those threads. Invocations within one call are serialized: the callback
    /// never runs concurrently with itself. If the callback throws, no further invocations happen and the first exception is
    /// rethrown after the traversal.
    /// </para>
    /// </remarks>
    /// <exception cref="NotSupportedException">A scene contains geometry whose type is not <see cref="RTCGeometryType.User"/>.</exception>
    /// <exception cref="InvalidOperationException">Embree reported an error, e.g. a scene is not committed.</exception>
    public unsafe void Collide(Scene otherScene, Action<CollisionResult> callback)
    {
        ThrowIfDisposed();
        if (otherScene == null)
            throw new ArgumentNullException(nameof(otherScene));
        if (callback == null)
            throw new ArgumentNullException(nameof(callback));

        var unsupported = m_geometries.Values.Concat(otherScene.m_geometries.Values).FirstOrDefault(g => g.Type != RTCGeometryType.User);
        if (unsupported != null)
            throw new NotSupportedException($"Scene.Collide supports only user geometry (Embree rtcCollide); found {unsupported.Type} ({unsupported.GetType().Name}).");

        // rtcCollide crashes on a second scene that is uncommitted or has no primitives; rtcGetSceneBounds reports the former.
        var bounds = Bounds;
        ThrowOnEmbreeError(m_device, "rtcGetSceneBounds");
        var otherBounds = otherScene.Bounds;
        ThrowOnEmbreeError(otherScene.m_device, "rtcGetSceneBounds");
        if (bounds.IsInvalid || otherBounds.IsInvalid)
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

        if (callbackException != null)
            ExceptionDispatchInfo.Capture(callbackException).Throw();
        ThrowOnEmbreeError(m_device, "rtcCollide");
    }

    private static void ThrowOnEmbreeError(Device device, string call)
    {
        var error = EmbreeAPI.rtcGetDeviceError(device.Handle);
        if (error != RTCDeviceError.None)
            throw new InvalidOperationException($"[Embree] {error}: {call} - {Marshal.PtrToStringAnsi(EmbreeAPI.rtcGetDeviceLastErrorMessage(device.Handle))}");
    }
}
