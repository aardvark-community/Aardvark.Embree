using Aardvark.Base;
using System;
using Xunit;

namespace Aardvark.Embree.Tests;

/// <summary>
/// Geometry constructors over existing buffers: offsets are in elements of the respective buffer,
/// and the buffers stay owned by the caller.
/// Every buffer starts with decoy elements that must not be used.
/// </summary>
public class ExistingBufferGeometryTests
{
    private static readonly V3f Decoy = new(100, 100, 100);

    private static float HitT(Device device, EmbreeGeometry geometry, V3f origin)
    {
        using var scene = new Scene(device, RTCBuildQuality.Medium, dynamic: false);
        scene.AttachGeometry(geometry);
        scene.Commit();
        var hit = new RayHit();
        Assert.True(scene.Intersect(origin, new V3f(0, 0, -1), ref hit), "ray must hit the geometry at the offset");
        return hit.T;
    }

    [Fact]
    public unsafe void TriangleGeometry_UsesElementOffsetsForVerticesAndIndices()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { Decoy, Decoy, new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) });
        int[] indexData = { 9, 9, 9, 0, 1, 2 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        using var triangle = new TriangleGeometry(device, vertices, 2, 3, indices, 3, 1, RTCBuildQuality.Medium);

        Assert.Equal(1f, HitT(device, triangle, new V3f(0.25f, 0.25f, 1)), 4);
        Assert.Equal(new V3f(0, 0, 0), triangle.GetVertexDataPointer()[0]);

        triangle.UpdateVertices(new ReadOnlyMemory<V3f>(new[] { new V3f(0, 0, -1), new V3f(1, 0, -1), new V3f(0, 1, -1) }));
        Assert.Equal(Decoy, vertices.GetDataPointer()[1]);
        Assert.Equal(new V3f(0, 0, -1), vertices.GetDataPointer()[2]);
    }

    [Fact]
    public void TriangleGeometry_TwoGeometriesShareOneVertexBuffer()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[]
        {
            new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0),
            new V3f(5, 0, 0), new V3f(6, 0, 0), new V3f(5, 1, 0),
        });
        int[] indexData = { 0, 1, 2 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        using var first = new TriangleGeometry(device, vertices, 0, 3, indices, 0, 1, RTCBuildQuality.Medium);
        using var second = new TriangleGeometry(device, vertices, 3, 3, indices, 0, 1, RTCBuildQuality.Medium);

        Assert.Equal(1f, HitT(device, first, new V3f(0.25f, 0.25f, 1)), 4);
        Assert.Equal(1f, HitT(device, second, new V3f(5.25f, 0.25f, 1)), 4);
    }

    [Fact]
    public unsafe void DisposingAGeometry_LeavesCallerBuffersAndOtherGeometriesUsable()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[]
        {
            new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0),
            new V3f(5, 0, 0), new V3f(6, 0, 0), new V3f(5, 1, 0),
        });
        int[] indexData = { 0, 1, 2 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        var first = new TriangleGeometry(device, vertices, 0, 3, indices, 0, 1, RTCBuildQuality.Medium);
        using var second = new TriangleGeometry(device, vertices, 3, 3, indices, 0, 1, RTCBuildQuality.Medium);

        first.Dispose();

        Assert.NotEqual(IntPtr.Zero, vertices.Handle);
        Assert.Equal(new V3f(0, 0, 0), vertices.GetDataPointer()[0]);
        second.UpdateVertices(new ReadOnlyMemory<V3f>(new[] { new V3f(5, 0, -1), new V3f(6, 0, -1), new V3f(5, 1, -1) }));
        second.UpdateBuffer(RTCBufferType.Vertex);
        second.Commit();
        Assert.Equal(2f, HitT(device, second, new V3f(5.25f, 0.25f, 1)), 4);
    }

    [Fact]
    public unsafe void QuadGeometry_UsesElementOffsetsForVerticesAndIndices()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { Decoy, new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(1, 1, 0), new V3f(0, 1, 0) });
        int[] indexData = { 9, 9, 9, 9, 0, 1, 2, 3 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        using var quad = new QuadGeometry(device, vertices, 1, 4, indices, 4, 1, RTCBuildQuality.Medium);

        Assert.Equal(1f, HitT(device, quad, new V3f(0.75f, 0.75f, 1)), 4);
        Assert.Equal(new V3f(0, 0, 0), quad.GetVertexDataPointer()[0]);

        quad.UpdateVertices(new ReadOnlyMemory<V3f>(new[] { new V3f(0, 0, -1), new V3f(1, 0, -1), new V3f(1, 1, -1), new V3f(0, 1, -1) }));
        Assert.Equal(Decoy, vertices.GetDataPointer()[0]);
        Assert.Equal(new V3f(0, 0, -1), vertices.GetDataPointer()[1]);
    }

    [Fact]
    public unsafe void GridGeometry_UsesElementOffsetsForVerticesAndGrids()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { Decoy, Decoy, new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0), new V3f(1, 1, 0) });
        var decoyGrid = new RTCGrid { startVertexID = 0, stride = 1, width = 1, height = 1 };
        var grid = new RTCGrid { startVertexID = 0, stride = 2, width = 2, height = 2 };
        using var grids = EmbreeBuffer.Create(device, new[] { decoyGrid, grid });
        using var geometry = new GridGeometry(device, vertices, 2, 4, grids, 1, 1, RTCBuildQuality.Medium);

        Assert.Equal(1f, HitT(device, geometry, new V3f(0.75f, 0.75f, 1)), 4);
        Assert.Equal(new V3f(0, 0, 0), geometry.GetVertexDataPointer()[0]);
        Assert.Equal(2u, geometry.GetGridDataPointer()[0].stride);
    }

    [Fact]
    public unsafe void SphereGeometry_UsesElementOffset()
    {
        using var device = new Device();
        using var points = EmbreeBuffer.Create(device, new[] { new Point(Decoy, 1), new Point(new V3f(5, 0, 0), 1) });
        using var spheres = new SphereGeometry(device, points, 1, 1, RTCBuildQuality.Medium);

        Assert.Equal(9f, HitT(device, spheres, new V3f(5, 0, 10)), 3);
        Assert.Equal(new V3f(5, 0, 0), spheres.GetPointDataPointer()[0].Position);
    }

    [Fact]
    public unsafe void DiscGeometry_UsesElementOffset()
    {
        using var device = new Device();
        using var points = EmbreeBuffer.Create(device, new[] { new Point(Decoy, 1), new Point(new V3f(5, 0, 0), 1) });
        using var discs = new DiscGeometry(device, points, 1, 1, RTCBuildQuality.Medium);

        Assert.Equal(10f, HitT(device, discs, new V3f(5, 0, 10)), 3);
        Assert.Equal(new V3f(5, 0, 0), discs.GetPointDataPointer()[0].Position);
    }

    [Fact]
    public unsafe void OrientedDiscGeometry_AppliesElementOffsetWithEachBufferStride()
    {
        using var device = new Device();
        using var positions = EmbreeBuffer.Create(device, new[] { new Point(Decoy, 1), new Point(Decoy, 1), new Point(new V3f(5, 0, 0), 1) });
        using var normals = EmbreeBuffer.Create(device, new[] { new V3f(1, 0, 0), new V3f(1, 0, 0), new V3f(0, 0, 1) });
        using var discs = new OrientedDiscGeometry(device, positions, normals, 2, 1, RTCBuildQuality.Medium);

        Assert.Equal(10f, HitT(device, discs, new V3f(5, 0, 10)), 3);
        Assert.Equal(new V3f(5, 0, 0), discs.GetPositionDataPointer()[0].Position);
        Assert.Equal(new V3f(0, 0, 1), discs.GetNormalDataPointer()[0]);
    }

    [Theory]
    [InlineData(-1, 3)]
    [InlineData(0, 4)]
    [InlineData(2, 2)]
    public void BufferConstructors_RejectRangesOutsideTheBuffer(int offset, int count)
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) });
        int[] indexData = { 0, 1, 2, 0 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        using var points = EmbreeBuffer.Create(device, new[] { new Point(V3f.Zero, 1), new Point(V3f.Zero, 1), new Point(V3f.Zero, 1) });
        using var grids = EmbreeBuffer.Create(device, new[] { new RTCGrid { stride = 1, width = 1, height = 1 } });

        Assert.Throws<ArgumentOutOfRangeException>(() => new TriangleGeometry(device, vertices, offset, count, indices, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuadGeometry(device, vertices, offset, count, indices, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridGeometry(device, vertices, offset, count, grids, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SphereGeometry(device, points, offset, count, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiscGeometry(device, points, offset, count, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrientedDiscGeometry(device, points, vertices, offset, count, RTCBuildQuality.Medium));
    }

    [Fact]
    public void BufferConstructors_ValidateRangesBeforeCreatingTheNativeGeometry()
    {
        // With a disposed device, creating the native geometry throws ObjectDisposedException;
        // range validation must come first so that a rejected call allocates nothing.
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) });
        int[] indexData = { 0, 1, 2, 0 };
        using var indices = EmbreeBuffer.Create(device, indexData);
        using var points = EmbreeBuffer.Create(device, new[] { new Point(V3f.Zero, 1) });
        using var grids = EmbreeBuffer.Create(device, new[] { new RTCGrid { stride = 1, width = 1, height = 1 } });
        var disposed = new Device();
        disposed.Dispose();

        Assert.Throws<ArgumentOutOfRangeException>(() => new TriangleGeometry(disposed, vertices, 0, 4, indices, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuadGeometry(disposed, vertices, 0, 4, indices, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GridGeometry(disposed, vertices, 0, 4, grids, 0, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SphereGeometry(disposed, points, 0, 2, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DiscGeometry(disposed, points, 0, 2, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrientedDiscGeometry(disposed, points, vertices, 0, 2, RTCBuildQuality.Medium));
    }

    [Fact]
    public void BufferConstructors_RejectIndexRangesOutsideTheIndexBuffer()
    {
        using var device = new Device();
        using var vertices = EmbreeBuffer.Create(device, new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(1, 1, 0), new V3f(0, 1, 0) });
        int[] indexData = { 0, 1, 2, 3 };
        using var indices = EmbreeBuffer.Create(device, indexData);

        Assert.Throws<ArgumentOutOfRangeException>(() => new TriangleGeometry(device, vertices, 0, 4, indices, 2, 1, RTCBuildQuality.Medium));
        Assert.Throws<ArgumentOutOfRangeException>(() => new QuadGeometry(device, vertices, 0, 4, indices, 1, 1, RTCBuildQuality.Medium));
    }
}
