using Aardvark.Base;
using System;
using System.Collections.Generic;
using System.Threading;
using Xunit;

namespace Aardvark.Embree.Tests;

/// <summary>
/// Tests for Scene.Collide on user geometry boxes, the only geometry type rtcCollide supports.
/// </summary>
public class CollisionTests
{
    private sealed class CallbackException : Exception;

    private static unsafe UserGeometry CreateBoxes(Device device, params Box3f[] boxes)
    {
        RTCBoundsFunction bounds = args =>
        {
            var box = boxes[args->primID];
            *args->bounds_o = new RTCBounds { lower = box.Min, upper = box.Max };
        };
        RTCIntersectFunction intersect = args => { };
        return new UserGeometry(device, (uint)boxes.Length, bounds, intersect);
    }

    private static Scene CreateScene(Device device, params EmbreeGeometry[] geometries)
    {
        var scene = new Scene(device, RTCBuildQuality.Medium, dynamic: false);
        foreach (var geometry in geometries)
            scene.AttachGeometry(geometry);
        scene.Commit();
        return scene;
    }

    private static Box3f Cube(float x) => new(new V3f(x, 0, 0), new V3f(x + 1, 1, 1));

    /// <summary>
    /// n^3 unit-spaced boxes of half size 0.6, and n^3 boxes of half size 0.3 offset by 0.5 on every axis.
    /// No two boxes touch exactly, so overlap is unambiguous.
    /// </summary>
    private static (Box3f[] a, Box3f[] b) CreateGrids(int n)
    {
        var a = new Box3f[n * n * n];
        var b = new Box3f[n * n * n];
        var i = 0;
        for (var x = 0; x < n; x++)
            for (var y = 0; y < n; y++)
                for (var z = 0; z < n; z++, i++)
                {
                    var c = new V3f(x, y, z);
                    a[i] = new Box3f(c - new V3f(0.6f), c + new V3f(0.6f));
                    b[i] = new Box3f(c + new V3f(0.2f), c + new V3f(0.8f));
                }
        return (a, b);
    }

    private static HashSet<(uint, uint, uint, uint)> BruteForceOverlaps(Box3f[] a, Box3f[] b)
    {
        var pairs = new HashSet<(uint, uint, uint, uint)>();
        for (uint i = 0; i < a.Length; i++)
            for (uint j = 0; j < b.Length; j++)
                if (a[i].Min.AllSmallerOrEqual(b[j].Max) && b[j].Min.AllSmallerOrEqual(a[i].Max))
                    pairs.Add((0, i, 0, j));
        return pairs;
    }

    private static HashSet<(uint, uint, uint, uint)> Pairs(IEnumerable<Scene.CollisionResult> collisions)
    {
        var pairs = new HashSet<(uint, uint, uint, uint)>();
        foreach (var c in collisions)
            pairs.Add((c.GeometryId0, c.PrimitiveId0, c.GeometryId1, c.PrimitiveId1));
        return pairs;
    }

    private static (uint, uint, uint, uint) Pair(Scene.CollisionResult c) =>
        (c.GeometryId0, c.PrimitiveId0, c.GeometryId1, c.PrimitiveId1);

    [Fact]
    public void Collide_OverlappingBoxes_ReportsPair()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(10));
        using var g1 = CreateBoxes(device, Cube(0.5f), Cube(20));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        Assert.Equal((0u, 0u, 0u, 0u), Pair(Assert.Single(s0.Collide(s1))));
    }

    [Fact]
    public void Collide_TouchingBoxes_ReportsPair()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(5));
        using var g1 = CreateBoxes(device, Cube(1), Cube(12));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        Assert.Equal((0u, 0u, 0u, 0u), Pair(Assert.Single(s0.Collide(s1))));
    }

    [Fact]
    public void Collide_SeparatedBoxes_ReportsNothing()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(2));
        using var g1 = CreateBoxes(device, Cube(10), Cube(12));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        Assert.Empty(s0.Collide(s1));
    }

    [Theory]
    [InlineData("no geometry")]
    [InlineData("zero primitives")]
    [InlineData("disabled geometry")]
    public void Collide_EmptyScene_ReportsNothingInEitherOrder(string kind)
    {
        using var device = new Device();
        using var boxes = CreateBoxes(device, Cube(0), Cube(2));
        using var scene = CreateScene(device, boxes);
        using var emptyGeometry = kind == "zero primitives" ? CreateBoxes(device) : CreateBoxes(device, Cube(0));
        if (kind == "disabled geometry")
        {
            EmbreeAPI.rtcDisableGeometry(emptyGeometry.Handle);
            emptyGeometry.Commit();
        }
        using var emptyScene = kind == "no geometry" ? CreateScene(device) : CreateScene(device, emptyGeometry);

        Assert.Empty(scene.Collide(emptyScene));
        Assert.Empty(emptyScene.Collide(scene));
    }

    [Fact]
    public void Collide_ResultFields_MapToSceneGeometryAndPrimitive()
    {
        using var device = new Device();
        using var g00 = CreateBoxes(device, Cube(0));
        using var g01 = CreateBoxes(device, Cube(10), Cube(20), Cube(30));
        using var g10 = CreateBoxes(device, Cube(100), Cube(30.5f));
        using var s0 = CreateScene(device, g00, g01);
        using var s1 = CreateScene(device, g10);

        Assert.Equal((1u, 2u, 0u, 1u), Pair(Assert.Single(s0.Collide(s1))));
        Assert.Equal((0u, 1u, 1u, 2u), Pair(Assert.Single(s1.Collide(s0))));
    }

    [Fact]
    public void Collide_ActionOverload_ReceivesGeometryAndPrimitiveIds()
    {
        using var device = new Device();
        using var g00 = CreateBoxes(device, Cube(0));
        using var g01 = CreateBoxes(device, Cube(10), Cube(20), Cube(30));
        using var g10 = CreateBoxes(device, Cube(100), Cube(30.5f));
        using var s0 = CreateScene(device, g00, g01);
        using var s1 = CreateScene(device, g10);

        var received = new List<Scene.CollisionResult>();
        s0.Collide(s1, received.Add);

        Assert.Equal((1u, 2u, 0u, 1u), Pair(Assert.Single(received)));
    }

    [Fact]
    public void Collide_MultipleOverlaps_ReportsEachPair()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(10), Cube(20));
        using var g1 = CreateBoxes(device, Cube(0.5f), Cube(10.5f), Cube(50));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        var collisions = s0.Collide(s1);

        Assert.Equal(2, collisions.Count);
        Assert.Equal(new HashSet<(uint, uint, uint, uint)> { (0, 0, 0, 0), (0, 1, 0, 1) }, Pairs(collisions));
    }

    [Fact]
    public void Collide_SceneWithItself_ReportsBothOrdersAndNoSelfPairs()
    {
        using var device = new Device();
        using var g = CreateBoxes(device, Cube(0), Cube(0.5f), Cube(10));
        using var scene = CreateScene(device, g);

        var collisions = scene.Collide(scene);

        Assert.Equal(2, collisions.Count);
        Assert.Equal(new HashSet<(uint, uint, uint, uint)> { (0, 0, 0, 1), (0, 1, 0, 0) }, Pairs(collisions));
    }

    [Fact]
    public void Collide_SeparateScenesWithIdenticalContent_ReportsSelfPairs()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(0.5f), Cube(10));
        using var g1 = CreateBoxes(device, Cube(0), Cube(0.5f), Cube(10));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        var collisions = s0.Collide(s1);

        Assert.Equal(5, collisions.Count);
        Assert.Equal(
            new HashSet<(uint, uint, uint, uint)> { (0, 0, 0, 0), (0, 0, 0, 1), (0, 1, 0, 0), (0, 1, 0, 1), (0, 2, 0, 2) },
            Pairs(collisions));
    }

    [Fact]
    public void Collide_NoOverlap_DoesNotInvokeCallback()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(2));
        using var g1 = CreateBoxes(device, Cube(10), Cube(12));
        using var s0 = CreateScene(device, g0);
        using var s1 = CreateScene(device, g1);

        var invocations = 0;
        s0.Collide(s1, _ => invocations++);

        Assert.Equal(0, invocations);
    }

    [Fact]
    public void Collide_LargeGrid_ReportsExactlyTheBoundsOverlaps()
    {
        var (a, b) = CreateGrids(20);
        using var device = new Device();
        using var ga = CreateBoxes(device, a);
        using var gb = CreateBoxes(device, b);
        using var sa = CreateScene(device, ga);
        using var sb = CreateScene(device, gb);

        var expected = BruteForceOverlaps(a, b);
        var collisions = sa.Collide(sb);

        Assert.Equal(expected.Count, collisions.Count);
        Assert.Equal(expected, Pairs(collisions));
    }

    [Fact]
    public void Collide_LowBuildQuality_ReportsEveryBoundsOverlap()
    {
        var (a, b) = CreateGrids(10);
        using var device = new Device();
        using var ga = CreateBoxes(device, a);
        using var gb = CreateBoxes(device, b);
        using var sa = new Scene(device, RTCBuildQuality.Low, dynamic: false);
        using var sb = new Scene(device, RTCBuildQuality.Low, dynamic: false);
        sa.AttachGeometry(ga);
        sa.Commit();
        sb.AttachGeometry(gb);
        sb.Commit();

        Assert.Superset(BruteForceOverlaps(a, b), Pairs(sa.Collide(sb)));
    }

    [Fact]
    public void Collide_ActionOverload_InvokesOncePerListResult()
    {
        var (a, b) = CreateGrids(20);
        using var device = new Device();
        using var ga = CreateBoxes(device, a);
        using var gb = CreateBoxes(device, b);
        using var sa = CreateScene(device, ga);
        using var sb = CreateScene(device, gb);

        var invocations = 0;
        sa.Collide(sb, _ => invocations++);

        Assert.Equal(sa.Collide(sb).Count, invocations);
    }

    [Fact]
    public void Collide_ActionOverload_NeverRunsCallbacksConcurrently()
    {
        var (a, b) = CreateGrids(10);
        using var device = new Device();
        using var ga = CreateBoxes(device, a);
        using var gb = CreateBoxes(device, b);
        using var sa = CreateScene(device, ga);
        using var sb = CreateScene(device, gb);

        var active = 0;
        var maxActive = 0;
        sa.Collide(sb, _ =>
        {
            var now = Interlocked.Increment(ref active);
            if (now > maxActive) maxActive = now;
            Thread.SpinWait(100);
            Interlocked.Decrement(ref active);
        });

        Assert.Equal(1, maxActive);
    }

    [Fact]
    public void Collide_CallbackThrows_RethrowsAfterTraversalAndStopsCallbacks()
    {
        var (a, b) = CreateGrids(10);
        using var device = new Device();
        using var ga = CreateBoxes(device, a);
        using var gb = CreateBoxes(device, b);
        using var sa = CreateScene(device, ga);
        using var sb = CreateScene(device, gb);

        var invocations = 0;
        Assert.Throws<CallbackException>(() => sa.Collide(sb, _ =>
        {
            invocations++;
            throw new CallbackException();
        }));

        Assert.Equal(1, invocations);
    }

    [Fact]
    public void Collide_TriangleGeometry_ThrowsNotSupported()
    {
        using var device = new Device();
        var vertices = new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) };
        var indices = new[] { 0, 1, 2 };
        using var triangle = new TriangleGeometry(device, vertices, indices, RTCBuildQuality.Medium);
        using var mixedTriangle = new TriangleGeometry(device, vertices, indices, RTCBuildQuality.Medium);
        using var boxes = CreateBoxes(device, Cube(0), Cube(2));
        using var mixedBoxes = CreateBoxes(device, Cube(0), Cube(2));
        using var triangleScene = CreateScene(device, triangle);
        using var mixedScene = CreateScene(device, mixedBoxes, mixedTriangle);
        using var boxScene = CreateScene(device, boxes);

        Assert.Throws<NotSupportedException>(() => triangleScene.Collide(boxScene));
        Assert.Throws<NotSupportedException>(() => boxScene.Collide(triangleScene));
        Assert.Throws<NotSupportedException>(() => boxScene.Collide(mixedScene, _ => { }));
    }

    [Fact]
    public void Collide_UncommittedScene_ThrowsEmbreeError()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(2));
        using var g1 = CreateBoxes(device, Cube(0), Cube(2));
        using var uncommitted = new Scene(device, RTCBuildQuality.Medium, dynamic: false);
        uncommitted.AttachGeometry(g0);
        using var committed = CreateScene(device, g1);

        var error = Assert.Throws<InvalidOperationException>(() => uncommitted.Collide(committed));

        Assert.Contains("scene not committed", error.Message);
    }

    [Fact]
    public void Collide_UncommittedOtherScene_ThrowsEmbreeError()
    {
        using var device = new Device();
        using var g0 = CreateBoxes(device, Cube(0), Cube(2));
        using var g1 = CreateBoxes(device, Cube(0), Cube(2));
        using var committed = CreateScene(device, g0);
        using var uncommitted = new Scene(device, RTCBuildQuality.Medium, dynamic: false);
        uncommitted.AttachGeometry(g1);

        var error = Assert.Throws<InvalidOperationException>(() => committed.Collide(uncommitted));

        Assert.Contains("scene not committed", error.Message);
    }

    [Fact]
    public unsafe void Collide_UserTypeGeometryWithoutWrapper_ReportsPair()
    {
        using var device = new Device();
        using var raw = new EmbreeGeometry(device, RTCGeometryType.User);
        RTCBoundsFunction bounds = args => *args->bounds_o = new RTCBounds { lower = new V3f(0, 0, 0), upper = new V3f(1, 1, 1) };
        EmbreeAPI.rtcSetGeometryUserPrimitiveCount(raw.Handle, 1);
        EmbreeAPI.rtcSetGeometryBoundsFunction(raw.Handle, System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(bounds), IntPtr.Zero);
        raw.Commit();
        using var boxes = CreateBoxes(device, Cube(0));
        using var rawScene = CreateScene(device, raw);
        using var boxScene = CreateScene(device, boxes);

        var collisions = rawScene.Collide(boxScene);

        Assert.Equal(new[] { (0u, 0u, 0u, 0u) }, Pairs(collisions));
        GC.KeepAlive(bounds);
    }
}
