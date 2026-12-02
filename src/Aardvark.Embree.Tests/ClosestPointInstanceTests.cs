using Aardvark.Base;
using System;
using System.Collections.Generic;
using Xunit;

namespace Aardvark.Embree.Tests;

/// <summary>
/// Scene.GetClosestPoint through InstanceGeometry and InstanceArray, checked against world-space triangles.
/// </summary>
public class ClosestPointInstanceTests
{
    private const uint Invalid = 0xFFFFFFFF;
    private static readonly V3f[] unitTriangle = { new(0, 0, 0), new(1, 0, 0), new(0, 1, 0) };
    private static readonly int[] oneTriangle = { 0, 1, 2 };
    private static readonly int[] twoTriangles = { 0, 1, 2, 3, 4, 5 };
    private static readonly int[] oneQuad = { 0, 1, 2, 3 };

    private static Affine3f Transform(string name) => name switch
    {
        "identity" => Affine3f.Identity,
        "translated" => Affine3f.Translation(5, 5, 0),
        "scaled" => Affine3f.Scale(2),
        "rotatedZ90Translated" => Affine3f.Translation(3, 1, 0) * Affine3f.RotationZ((float)Constant.PiHalf),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static void AssertClose(V3f expected, V3f actual)
        => Assert.True((expected - actual).Length < 1e-4f, $"expected {expected}, actual {actual}");

    [Theory]
    [InlineData("identity")]
    [InlineData("translated")]
    [InlineData("scaled")]
    [InlineData("rotatedZ90Translated")]
    public void InstanceGeometry_ReturnsPointOnWorldSpaceTriangle(string transformName)
    {
        var transform = Transform(transformName);
        using var device = new Device();
        using var mesh = new TriangleGeometry(device, unitTriangle, oneTriangle, RTCBuildQuality.High);
        using var instance = new InstanceGeometry(device, mesh, transform);
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var instanceId = scene.AttachGeometry(instance);
        scene.Commit();

        // Every transform keeps the triangle in the z = 0 plane and preserves barycentric coordinates.
        var expected = transform.TransformPos(new V3f(0.25f, 0.25f, 0));
        var result = scene.GetClosestPoint(expected + new V3f(0, 0, 1));

        Assert.True(result.IsValid);
        AssertClose(expected, result.Point);
        Assert.Equal(1f, result.DistanceSquared, 4);
        Assert.Equal(0.25f, result.UV.X, 4);
        Assert.Equal(0.25f, result.UV.Y, 4);
        Assert.Equal(0u, result.GeomID);
        Assert.Equal(0u, result.PrimID);
        Assert.Equal(instanceId, result.InstanceId);
        Assert.Equal(0u, result.InstancePrimitiveId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaxRadius_IsWorldSpaceLimit(bool instanced)
    {
        // A single-primitive BVH is a root leaf, so Embree calls back without testing the radius.
        var transform = Affine3f.Translation(0, 0, 3) * Affine3f.Scale(0.5f);
        using var device = new Device();
        using var mesh = new TriangleGeometry(device,
            instanced ? unitTriangle : Array.ConvertAll(unitTriangle, v => transform.TransformPos(v)), oneTriangle, RTCBuildQuality.High);
        using var instance = instanced ? new InstanceGeometry(device, mesh, transform) : null;
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        scene.AttachGeometry(instanced ? instance : mesh);
        scene.Commit();

        var outside = scene.GetClosestPoint(V3f.Zero, maxRadius: 2.9f);
        Assert.False(outside.IsValid);
        Assert.Equal(float.PositiveInfinity, outside.DistanceSquared);
        var inside = scene.GetClosestPoint(V3f.Zero, maxRadius: 3.1f);
        Assert.True(inside.IsValid);
        AssertClose(new V3f(0, 0, 3), inside.Point);
    }

    [Fact]
    public void MixedScene_ResolvesDirectAndInstancedPrimitives()
    {
        using var device = new Device();
        using var direct = new TriangleGeometry(device, unitTriangle, oneTriangle, RTCBuildQuality.High);
        // 100 separate triangles along X: triangle k spans [k, k + 0.5] x [0, 0.5].
        var stripVertices = new V3f[300];
        var stripIndices = new int[300];
        for (int k = 0; k < 100; k++)
        {
            stripVertices[3 * k + 0] = new V3f(k, 0, 0);
            stripVertices[3 * k + 1] = new V3f(k + 0.5f, 0, 0);
            stripVertices[3 * k + 2] = new V3f(k, 0.5f, 0);
            for (int c = 0; c < 3; c++) stripIndices[3 * k + c] = 3 * k + c;
        }
        using var strip = new TriangleGeometry(device, stripVertices, stripIndices, RTCBuildQuality.High);
        using var instance = new InstanceGeometry(device, strip, Affine3f.Translation(0, 10, 0));
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var directId = scene.AttachGeometry(direct);
        var instanceId = scene.AttachGeometry(instance);
        scene.Commit();
        Assert.Equal(0u, directId);

        var nearStrip = scene.GetClosestPoint(new V3f(57.1f, 10.1f, 0.5f));
        Assert.True(nearStrip.IsValid);
        AssertClose(new V3f(57.1f, 10.1f, 0), nearStrip.Point);
        Assert.Equal(0u, nearStrip.GeomID);
        Assert.Equal(57u, nearStrip.PrimID);
        Assert.Equal(instanceId, nearStrip.InstanceId);
        Assert.Equal(0u, nearStrip.InstancePrimitiveId);

        var nearDirect = scene.GetClosestPoint(new V3f(0.25f, 0.25f, 0.5f));
        Assert.True(nearDirect.IsValid);
        AssertClose(new V3f(0.25f, 0.25f, 0), nearDirect.Point);
        Assert.Equal(directId, nearDirect.GeomID);
        Assert.Equal(0u, nearDirect.PrimID);
        Assert.Equal(Invalid, nearDirect.InstanceId);
        Assert.Equal(Invalid, nearDirect.InstancePrimitiveId);
    }

    [Fact]
    public void InstanceArray_SingleScene_ReportsElementAndWorldPoint()
    {
        using var device = new Device();
        using var mesh = new TriangleGeometry(device, unitTriangle, oneTriangle, RTCBuildQuality.High);
        using var child = new Scene(device, RTCBuildQuality.High, dynamic: false);
        child.AttachGeometry(mesh);
        child.Commit();
        var transforms = new[] { Affine3f.Identity, Transform("rotatedZ90Translated") };
        using var array = new InstanceArray(device, child, 2);
        array.SetTransformBuffer(transforms);
        array.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var arrayId = scene.AttachGeometry(array);
        scene.Commit();

        for (uint element = 0; element < 2; element++)
        {
            var expected = transforms[element].TransformPos(new V3f(0.25f, 0.25f, 0));
            var result = scene.GetClosestPoint(expected + new V3f(0, 0, 0.5f));
            Assert.True(result.IsValid);
            AssertClose(expected, result.Point);
            Assert.Equal(0u, result.GeomID);
            Assert.Equal(0u, result.PrimID);
            Assert.Equal(arrayId, result.InstanceId);
            Assert.Equal(element, result.InstancePrimitiveId);
        }
    }

    [Fact]
    public void InstanceArray_MultipleScenes_ResolvesSceneThroughIndexBuffer()
    {
        using var device = new Device();
        using var single = new TriangleGeometry(device,
            new[] { new V3f(0, 5, 0), new V3f(1, 5, 0), new V3f(0, 6, 0) }, oneTriangle, RTCBuildQuality.High);
        using var pair = new TriangleGeometry(device,
            new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0), new V3f(3, 0, 0), new V3f(4, 0, 0), new V3f(3, 1, 0) },
            twoTriangles, RTCBuildQuality.High);
        using var singleScene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        singleScene.AttachGeometry(single);
        singleScene.Commit();
        using var pairScene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        pairScene.AttachGeometry(pair);
        pairScene.Commit();
        using var array = new InstanceArray(device, new[] { singleScene, pairScene }, 2);
        array.SetIndexBuffer(new uint[] { 1, 0 });
        array.SetTransformBuffer(new[] { Affine3f.Identity, Affine3f.Translation(10, 0, 0) });
        array.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var arrayId = scene.AttachGeometry(array);
        scene.Commit();

        // Element 0 instances pairScene.
        var onPair = scene.GetClosestPoint(new V3f(3.25f, 0.25f, 0.5f));
        Assert.True(onPair.IsValid);
        AssertClose(new V3f(3.25f, 0.25f, 0), onPair.Point);
        Assert.Equal(1u, onPair.PrimID);
        Assert.Equal(arrayId, onPair.InstanceId);
        Assert.Equal(0u, onPair.InstancePrimitiveId);

        // Element 1 instances singleScene.
        var onSingle = scene.GetClosestPoint(new V3f(10.25f, 5.25f, 0.5f));
        Assert.True(onSingle.IsValid);
        AssertClose(new V3f(10.25f, 5.25f, 0), onSingle.Point);
        Assert.Equal(0u, onSingle.PrimID);
        Assert.Equal(arrayId, onSingle.InstanceId);
        Assert.Equal(1u, onSingle.InstancePrimitiveId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InstanceOfNonTriangleGeometry_Throws(bool useArray)
    {
        using var device = new Device();
        using var quad = new QuadGeometry(device,
            new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(1, 1, 0), new V3f(0, 1, 0) },
            oneQuad, RTCBuildQuality.High);
        using var child = new Scene(device, RTCBuildQuality.High, dynamic: false);
        using var array = useArray ? new InstanceArray(device, child, 1) : null;
        using var instance = useArray ? null : new InstanceGeometry(device, quad, Affine3f.Identity);
        if (useArray)
        {
            child.AttachGeometry(quad);
            child.Commit();
            array.SetTransformBuffer(new[] { Affine3f.Identity });
            array.Commit();
        }
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        scene.AttachGeometry(useArray ? array : instance);
        scene.Commit();

        Assert.Throws<NotSupportedException>(() => scene.GetClosestPoint(new V3f(0.5f, 0.5f, 1)));
    }

    [Fact]
    public unsafe void InstanceAttachedThroughNativeApi_ThrowsInsteadOfCrashing()
    {
        using var device = new Device();
        using var mesh = new TriangleGeometry(device, unitTriangle, oneTriangle, RTCBuildQuality.High);
        using var child = new Scene(device, RTCBuildQuality.High, dynamic: false);
        child.AttachGeometry(mesh);
        child.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var instance = EmbreeAPI.rtcNewGeometry(device.Handle, RTCGeometryType.Instance);
        try
        {
            EmbreeAPI.rtcSetGeometryInstancedScene(instance, child.Handle);
            var identity = (M34f)Affine3f.Identity;
            EmbreeAPI.rtcSetGeometryTransform(instance, 0, RTCFormat.FLOAT3X4_ROW_MAJOR, (IntPtr)(&identity));
            EmbreeAPI.rtcCommitGeometry(instance);
            EmbreeAPI.rtcAttachGeometry(scene.Handle, instance);
            scene.Commit();

            // The instance is unknown to the wrapper; the callback's exception must reach the caller.
            Assert.Throws<NotSupportedException>(() => scene.GetClosestPoint(new V3f(0.25f, 0.25f, 1)));
        }
        finally
        {
            EmbreeAPI.rtcReleaseGeometry(instance);
        }
    }

    [Fact]
    public void RandomQueries_MatchBruteForceOverWorldTriangles()
    {
        // Two non-coplanar triangles, instanced with rotations, translations and non-uniform scales.
        var vertices = new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0), new V3f(0, 0, 1) };
        var indices = new[] { 0, 1, 2, 0, 2, 3 };
        var directTransform = Affine3f.Translation(-3, 0, 0);
        var instanceTransforms = new[]
        {
            Transform("rotatedZ90Translated"),
            Affine3f.Translation(0, 4, 0) * Affine3f.RotationX(0.5f) * Affine3f.Scale(new V3f(2, 0.5f, 1)),
        };
        var arrayTransforms = new[]
        {
            Affine3f.Translation(0, -4, 0) * Affine3f.RotationY(1.0f),
            Affine3f.Translation(4, -3, 1) * Affine3f.Scale(new V3f(0.5f, 1.5f, 1)),
        };

        using var device = new Device();
        using var mesh = new TriangleGeometry(device, vertices, indices, RTCBuildQuality.High);
        using var direct = new TriangleGeometry(device, Array.ConvertAll(vertices, v => directTransform.TransformPos(v)), indices, RTCBuildQuality.High);
        using var instance0 = new InstanceGeometry(device, mesh, instanceTransforms[0]);
        using var instance1 = new InstanceGeometry(device, mesh, instanceTransforms[1]);
        using var child = new Scene(device, RTCBuildQuality.High, dynamic: false);
        child.AttachGeometry(mesh);
        child.Commit();
        using var array = new InstanceArray(device, child, 2);
        array.SetTransformBuffer(arrayTransforms);
        array.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, dynamic: false);
        var directId = scene.AttachGeometry(direct);
        var instanceIds = new[] { scene.AttachGeometry(instance0), scene.AttachGeometry(instance1) };
        var arrayId = scene.AttachGeometry(array);
        scene.Commit();

        // World-space triangles keyed by (InstanceId, InstancePrimitiveId, GeomID, PrimID).
        var world = new Dictionary<(uint, uint, uint, uint), Triangle3d>();
        void Add(uint instanceId, uint instancePrimitiveId, uint geomId, Affine3f transform)
        {
            for (uint p = 0; p < 2; p++)
            {
                V3d Corner(int c) => (V3d)transform.TransformPos(vertices[indices[3 * p + c]]);
                world.Add((instanceId, instancePrimitiveId, geomId, p), new Triangle3d(Corner(0), Corner(1), Corner(2)));
            }
        }
        Add(Invalid, Invalid, directId, directTransform);
        for (int i = 0; i < 2; i++) Add(instanceIds[i], 0, 0, instanceTransforms[i]);
        for (uint e = 0; e < 2; e++) Add(arrayId, e, 0, arrayTransforms[e]);

        var random = new Random(1);
        for (int n = 0; n < 200; n++)
        {
            var query = new V3f(-6 + 13 * random.NextDouble(), -7 + 14 * random.NextDouble(), -3 + 7 * random.NextDouble());
            var bruteForce = double.PositiveInfinity;
            foreach (var triangle in world.Values)
                bruteForce = Math.Min(bruteForce, ((V3d)query - ((V3d)query).GetClosestPointOn(triangle)).LengthSquared);

            var result = scene.GetClosestPoint(query);

            var tolerance = 1e-4 * Math.Max(1, bruteForce);
            Assert.True(result.IsValid);
            Assert.True(Math.Abs(result.DistanceSquared - bruteForce) <= tolerance,
                $"query {query}: squared distance {result.DistanceSquared}, brute force {bruteForce}");
            Assert.True(Math.Abs((result.Point - query).LengthSquared - result.DistanceSquared) <= tolerance,
                $"query {query}: point {result.Point} is not at squared distance {result.DistanceSquared}");
            var key = (result.InstanceId, result.InstancePrimitiveId, result.GeomID, result.PrimID);
            Assert.True(world.TryGetValue(key, out var reported), $"query {query}: unknown primitive {key}");
            var offTriangle = ((V3d)result.Point - ((V3d)result.Point).GetClosestPointOn(reported)).Length;
            Assert.True(offTriangle < 1e-3, $"query {query}: point {result.Point} is {offTriangle} off the reported primitive {key}");
        }
    }
}
