using Aardvark.Base;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

public unsafe class ConstructorCleanupTests
{
    private sealed class InjectedFailure : Exception;

    private sealed class Resources : IDisposable
    {
        internal readonly Device Device = new(1);
        internal readonly V3f[] Vertices = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0), new(1, 1, 0)];
        internal readonly int[] Indices = [0, 1, 2];
        internal readonly EmbreeBuffer<V3f> VertexBuffer;
        internal readonly EmbreeBuffer<int> IndexBuffer;
        internal readonly EmbreeBuffer<int> QuadIndexBuffer;
        internal readonly EmbreeBuffer<Point> PointBuffer;
        internal readonly EmbreeBuffer<V3f> NormalBuffer;
        internal readonly EmbreeBuffer<RTCGrid> GridBuffer;
        internal readonly TriangleGeometry Triangle;
        internal readonly Scene Scene;

        internal Resources()
        {
            VertexBuffer = EmbreeBuffer.Create(Device, Vertices);
            IndexBuffer = EmbreeBuffer.Create(Device, Indices);
            QuadIndexBuffer = EmbreeBuffer.Create(Device, s_quadIndices);
            PointBuffer = EmbreeBuffer.Create(Device, new[] { new Point(V3f.Zero, 1) });
            NormalBuffer = EmbreeBuffer.Create(Device, new[] { V3f.ZAxis });
            GridBuffer = EmbreeBuffer.Create(Device, new[] { new RTCGrid { width = 2, height = 2, stride = 2 } });
            Triangle = new(Device, Vertices, Indices, RTCBuildQuality.Medium);
            Scene = new(Device, RTCBuildQuality.Medium, false);
            Scene.AttachGeometry(Triangle);
            Scene.Commit();
        }

        public void Dispose()
        {
            Scene.Dispose(); Triangle.Dispose(); GridBuffer.Dispose(); NormalBuffer.Dispose(); PointBuffer.Dispose();
            QuadIndexBuffer.Dispose(); IndexBuffer.Dispose(); VertexBuffer.Dispose(); Device.Dispose();
        }
    }

    private sealed class Ledger
    {
        internal readonly Dictionary<(string Kind, IntPtr Handle), int> Live = new();
        internal readonly InjectedFailure Failure = new();
        internal int Checkpoints;
        internal int FailAt;

        internal void Record(NativeConstruction.Event e)
        {
            if (e.Kind == null)
            {
                if (++Checkpoints == FailAt) throw Failure;
                return;
            }
            var key = (e.Kind, e.Handle);
            Live.TryGetValue(key, out var references);
            if (e.Checkpoint == "released")
            {
                Assert.True(references > 0, $"Unexpected or duplicate release of {e.Kind}");
                if (references == 1) Live.Remove(key);
                else Live[key] = references - 1;
            }
            else Live[key] = references + 1;
        }

        // A failing regression must not leave native resources behind in the test host.
        internal void ReleaseLeaks()
        {
            foreach (var kind in new[] { "Geometry", "Scene", "Buffer", "BVH", "Device", "GCHandle" })
                foreach (var item in Live.Where(p => p.Key.Kind == kind).ToArray())
                    for (int i = 0; i < item.Value; i++)
                        switch (kind)
                        {
                            case "Geometry": EmbreeAPI.rtcReleaseGeometry(item.Key.Handle); break;
                            case "Scene": EmbreeAPI.rtcReleaseScene(item.Key.Handle); break;
                            case "Buffer": EmbreeAPI.rtcReleaseBuffer(item.Key.Handle); break;
                            case "BVH": EmbreeAPI.rtcReleaseBVH(item.Key.Handle); break;
                            case "Device": EmbreeAPI.rtcReleaseDevice(item.Key.Handle); break;
                            case "GCHandle": GCHandle.FromIntPtr(item.Key.Handle).Free(); break;
                        }
            Live.Clear();
        }
    }

    private static readonly int[] s_triangleIndices = [0, 1, 2];
    private static readonly int[] s_quadIndices = [0, 1, 3, 2];
    private static readonly string[] s_constructorCases = ["Device", "Scene", "Geometry", "GeometryQuality", "BVH", "BufferMemory", "BufferSpan",
            "Triangle", "BorrowedTriangle", "Quad", "Grid", "Sphere", "Disc", "OrientedDisc",
            "SpherePoint", "DiscPoint", "OrientedDiscPoint", "Curve", "Subdivision", "MotionBlurTwo",
            "MotionBlurMany", "MotionBlurSpan", "Instance", "InstanceArray", "MultiSceneArray", "User",
            "BorrowedQuad", "BorrowedGrid", "BorrowedSphere", "BorrowedDisc", "BorrowedOrientedDisc"];

    public static IEnumerable<object[]> ConstructorCases() => s_constructorCases.Select(name => new object[] { name });

    private static readonly RTCBoundsFunction s_bounds = a =>
    {
        a->bounds_o->lower = V3f.Zero;
        a->bounds_o->upper = V3f.One;
    };
    private static readonly RTCIntersectFunction s_intersect = _ => { };

    private static IDisposable Construct(string name, Resources r) => name switch
    {
        "Device" => new Device(1),
        "Scene" => new Scene(r.Device, RTCBuildQuality.Medium, false),
        "Geometry" => new EmbreeGeometry(r.Device, RTCGeometryType.Triangle),
        "GeometryQuality" => new EmbreeGeometry(r.Device, RTCGeometryType.Triangle, RTCBuildQuality.Medium),
        "BVH" => new BVH(r.Device),
        "BufferMemory" => new EmbreeBuffer<V3f>(r.Device, (ReadOnlyMemory<V3f>)r.Vertices),
        "BufferSpan" => new EmbreeBuffer<V3f>(r.Device, (ReadOnlySpan<V3f>)r.Vertices),
        "Triangle" => new TriangleGeometry(r.Device, r.Vertices, r.Indices, RTCBuildQuality.Medium),
        "BorrowedTriangle" => new TriangleGeometry(r.Device, r.VertexBuffer, 0, 4, r.IndexBuffer, 0, 1, RTCBuildQuality.Medium),
        "Quad" => new QuadGeometry(r.Device, r.Vertices, s_quadIndices, RTCBuildQuality.Medium),
        "BorrowedQuad" => new QuadGeometry(r.Device, r.VertexBuffer, 0, 4, r.QuadIndexBuffer, 0, 1, RTCBuildQuality.Medium),
        "BorrowedGrid" => new GridGeometry(r.Device, r.VertexBuffer, 0, 4, r.GridBuffer, 0, 1, RTCBuildQuality.Medium),
        "BorrowedSphere" => new SphereGeometry(r.Device, r.PointBuffer, 0, 1, RTCBuildQuality.Medium),
        "BorrowedDisc" => new DiscGeometry(r.Device, r.PointBuffer, 0, 1, RTCBuildQuality.Medium),
        "BorrowedOrientedDisc" => new OrientedDiscGeometry(r.Device, r.PointBuffer, r.NormalBuffer, 0, 1, RTCBuildQuality.Medium),
        "Grid" => new GridGeometry(r.Device, r.Vertices, new[] { new RTCGrid { width = 2, height = 2, stride = 2 } }, RTCBuildQuality.Medium),
        "Sphere" => new SphereGeometry(r.Device, new[] { new Point(V3f.Zero, 1) }, RTCBuildQuality.Medium),
        "Disc" => new DiscGeometry(r.Device, new[] { new Point(V3f.Zero, 1) }, RTCBuildQuality.Medium),
        "OrientedDisc" => new OrientedDiscGeometry(r.Device, new[] { new OrientedPoint(V3f.Zero, 1, V3f.ZAxis) }, RTCBuildQuality.Medium),
        "SpherePoint" => new SpherePointGeometry(r.Device, new[] { new Point(V3f.Zero, 1) }, RTCBuildQuality.Medium),
        "DiscPoint" => new DiscPointGeometry(r.Device, new[] { new Point(V3f.Zero, 1) }, RTCBuildQuality.Medium),
        "OrientedDiscPoint" => new OrientedDiscPointGeometry(r.Device, new[] { new OrientedPoint(V3f.Zero, 1, V3f.ZAxis) }, RTCBuildQuality.Medium),
        "Curve" => new RoundBezierCurveGeometry(r.Device, r.Vertices.Select(p => new CurveVertex(p, 0.1f)).ToArray(), new uint[] { 0 }, RTCBuildQuality.Medium),
        "Subdivision" => new SubdivisionGeometry(r.Device, r.Vertices, new uint[] { 0, 1, 3, 2 }, new uint[] { 4 }, RTCBuildQuality.Medium),
        "MotionBlurTwo" => new MotionBlurGeometry(r.Device, (ReadOnlyMemory<V3f>)r.Vertices, r.Vertices, r.Indices, RTCBuildQuality.Medium),
        "MotionBlurMany" => new MotionBlurGeometry(r.Device, new ReadOnlyMemory<V3f>[] { r.Vertices, r.Vertices, r.Vertices }, r.Indices, RTCBuildQuality.Medium),
        "MotionBlurSpan" => new MotionBlurGeometry(r.Device, (ReadOnlySpan<V3f>)r.Vertices, r.Vertices, r.Indices, RTCBuildQuality.Medium),
        "Instance" => new InstanceGeometry(r.Device, r.Triangle, Affine3f.Identity),
        "InstanceArray" => new InstanceArray(r.Device, r.Scene, 1),
        "MultiSceneArray" => new InstanceArray(r.Device, new[] { r.Scene }, 1),
        "User" => new UserGeometry(r.Device, 1, s_bounds, s_intersect, userData: new object()),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(ConstructorCases))]
    public void EveryConstructionCheckpoint_ReleasesOwnedResourcesAndPreservesException(string name)
    {
        using var r = new Resources();
        // Retry with a fault at each successive managed checkpoint, until construction succeeds.
        for (int failAt = 1; failAt < 100; failAt++)
        {
            var ledger = new Ledger { FailAt = failAt };
            IDisposable value = null;
            try
            {
                using (NativeConstruction.Observe(ledger.Record))
                {
                    var error = Record.Exception(() => value = Construct(name, r));
                    if (value != null)
                    {
                        Assert.Null(error);
                        value.Dispose();
                        value.Dispose();
                        Assert.Empty(ledger.Live);
                        return;
                    }
                    Assert.Same(ledger.Failure, error);
                    Assert.Empty(ledger.Live);
                }
                Assert.NotEqual(IntPtr.Zero, r.VertexBuffer.Handle);
                Assert.NotEqual(IntPtr.Zero, r.IndexBuffer.Handle);
                Assert.NotEqual(IntPtr.Zero, r.QuadIndexBuffer.Handle);
                Assert.NotEqual(IntPtr.Zero, r.PointBuffer.Handle);
                Assert.NotEqual(IntPtr.Zero, r.NormalBuffer.Handle);
                Assert.NotEqual(IntPtr.Zero, r.GridBuffer.Handle);
                var hit = new RayHit();
                Assert.True(r.Scene.Intersect(new V3f(0.25f, 0.25f, 1), -V3f.ZAxis, ref hit));
                r.Device.CheckError("borrowed resources remain valid after failed construction");
            }
            finally { ledger.ReleaseLeaks(); }
        }
        Assert.Fail("Constructor never completed after all fault checkpoints");
    }

    private sealed class ThrowingMemory(InjectedFailure failure) : MemoryManager<V3f>
    {
        private readonly V3f[] m_data = [V3f.Zero, V3f.XAxis, V3f.YAxis];
        public override Span<V3f> GetSpan() => m_data;
        public override MemoryHandle Pin(int elementIndex = 0) => throw failure;
        public override void Unpin() { }
        protected override void Dispose(bool disposing) { }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PinFailure_ReleasesBufferAndEnclosingGeometry(bool geometry)
    {
        using var device = new Device(1);
        var ledger = new Ledger();
        using var memory = new ThrowingMemory(ledger.Failure);
        try
        {
            using (NativeConstruction.Observe(ledger.Record))
            {
                var error = Record.Exception(() =>
                {
                    if (geometry) _ = new TriangleGeometry(device, memory.Memory, s_triangleIndices, RTCBuildQuality.Medium);
                    else _ = new EmbreeBuffer<V3f>(device, memory.Memory);
                });
                Assert.Same(ledger.Failure, error);
                Assert.Empty(ledger.Live);
            }
        }
        finally { ledger.ReleaseLeaks(); }
    }

    [Fact]
    public void DisposedBorrowedBuffer_ReleasesGeometryWithoutDisposingOtherBuffer()
    {
        using var r = new Resources();
        using var disposed = EmbreeBuffer.Create(r.Device, r.Indices);
        disposed.Dispose();
        var ledger = new Ledger();
        try
        {
            using (NativeConstruction.Observe(ledger.Record))
            {
                Assert.Throws<ObjectDisposedException>(() => new TriangleGeometry(r.Device, r.VertexBuffer, 0, 4, disposed, 0, 1, RTCBuildQuality.Medium));
                Assert.Empty(ledger.Live);
            }
            Assert.NotEqual(IntPtr.Zero, r.VertexBuffer.Handle);
        }
        finally { ledger.ReleaseLeaks(); }
    }

    [Theory]
    [InlineData("Scene")]
    [InlineData("Geometry")]
    [InlineData("InstanceArray")]
    [InlineData("MultiSceneArray")]
    public void NativeSetupError_ReleasesNativeHandles(string kind)
    {
        using var r = new Resources();
        var ledger = new Ledger();
        try
        {
            using (NativeConstruction.Observe(ledger.Record))
            {
                var invalid = (RTCBuildQuality)int.MaxValue;
                Assert.Throws<InvalidOperationException>(() =>
                {
                    _ = kind switch
                    {
                        "Scene" => (IDisposable)new Scene(r.Device, invalid, false),
                        "Geometry" => new EmbreeGeometry(r.Device, RTCGeometryType.Triangle, invalid),
                        "InstanceArray" => new InstanceArray(r.Device, r.Scene, 1, invalid),
                        _ => new InstanceArray(r.Device, new[] { r.Scene }, 1, invalid),
                    };
                });
                Assert.Empty(ledger.Live);
            }
            r.Device.CheckError("constructor consumed its native error");
        }
        finally { ledger.ReleaseLeaks(); }
    }

    private sealed class DerivedTriangle(Device device, ReadOnlyMemory<V3f> vertices)
        : TriangleGeometry(device, vertices, s_triangleIndices, RTCBuildQuality.Medium)
    {
        protected override void Dispose(bool disposing) => throw new InvalidOperationException("Virtual disposal during construction");
    }

    [Fact]
    public void ConstructorRollback_DoesNotDispatchToDerivedDisposal()
    {
        using var device = new Device(1);
        var ledger = new Ledger();
        using var memory = new ThrowingMemory(ledger.Failure);
        try
        {
            using (NativeConstruction.Observe(ledger.Record))
            {
                Assert.Same(ledger.Failure, Record.Exception(() => new DerivedTriangle(device, memory.Memory)));
                Assert.Empty(ledger.Live);
            }
        }
        finally { ledger.ReleaseLeaks(); }
    }

    [Fact]
    public void UserGeometry_ConcurrentDisposalReleasesUserDataOnce()
    {
        using var device = new Device(1);
        var ledger = new Ledger();
        try
        {
            using (NativeConstruction.Observe(ledger.Record))
            {
                using var geometry = new UserGeometry(device, 1, s_bounds, s_intersect, userData: new object());
                System.Threading.Tasks.Parallel.For(0, 100, _ => geometry.Dispose());
                Assert.Empty(ledger.Live);
            }
        }
        finally { ledger.ReleaseLeaks(); }
    }
}
