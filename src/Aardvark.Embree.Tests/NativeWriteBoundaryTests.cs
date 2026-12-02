using Aardvark.Base;
using System;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

public unsafe class NativeWriteBoundaryTests
{
    private static readonly int[] triangleIndices = { 0, 1, 2 };
    private static readonly float[] packetRadii = { 100, 100, 100, 100 };
    private sealed class GuardedBuffer : IDisposable
    {
        private readonly IntPtr allocation;
        private readonly int total;
        public readonly byte* Pointer;
        public readonly int Size;

        public GuardedBuffer(int size, int alignment)
        {
            Size = size;
            total = size + alignment - 1 + 128;
            allocation = Marshal.AllocHGlobal(total);
            new Span<byte>((void*)allocation, total).Fill(0xA7);
            Pointer = (byte*)(((nuint)allocation + 64u + (uint)alignment - 1u) & ~((nuint)alignment - 1u));
            new Span<byte>(Pointer, size).Clear();
        }

        public void AssertGuards()
        {
            var start = (int)(Pointer - (byte*)allocation);
            for (int i = 0; i < start; i++) Assert.Equal((byte)0xA7, ((byte*)allocation)[i]);
            for (int i = start + Size; i < total; i++) Assert.Equal((byte)0xA7, ((byte*)allocation)[i]);
        }

        public void Dispose() => Marshal.FreeHGlobal(allocation);
    }

    private static TriangleGeometry Triangle(Device device) => new(device,
        new[] { new V3f(0, 0, 0), new V3f(1, 0, 0), new V3f(0, 1, 0) },
        triangleIndices, RTCBuildQuality.High);

    [Fact]
    public void ScalarInstanceArrayHit_WritesPrimitiveIdWithinNativeBuffer()
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var child = new Scene(device, RTCBuildQuality.High, false);
        child.AttachGeometry(geometry);
        child.Commit();
        using var array = new InstanceArray(device, child, 2);
        array.SetTransformBuffer(new[] { Affine3f.Identity, Affine3f.Translation(2, 0, 0) });
        array.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        var arrayId = scene.AttachGeometry(array);
        scene.Commit();
        using var buffer = new GuardedBuffer(Marshal.SizeOf<RTCRayHit>(), 16);
        using var contextBuffer = new GuardedBuffer(Marshal.SizeOf<RTCRayQueryContext>(), 16);
        var context = (RTCRayQueryContext*)contextBuffer.Pointer;
        EmbreeAPI.rtcInitRayQueryContext(ref *context);
        var rayhit = (RTCRayHit*)buffer.Pointer;
        rayhit->ray.org = new V3f(2.25f, 0.25f, 1);
        rayhit->ray.dir = new V3f(0, 0, -1);
        rayhit->ray.tfar = 100;
        rayhit->ray.mask = uint.MaxValue;
        rayhit->hit.geomID = rayhit->hit.instID_0 = rayhit->hit.instPrimID_0 = uint.MaxValue;
        var args = new RTCIntersectArguments { feature_mask = uint.MaxValue, context = (IntPtr)context };
        EmbreeAPI.rtcIntersect1(scene.Handle, rayhit, &args);
        Assert.False(device.CheckError("guarded scalar intersection"));
        buffer.AssertGuards();
        contextBuffer.AssertGuards();
        Assert.NotEqual(uint.MaxValue, rayhit->hit.geomID);
        Assert.Equal(arrayId, rayhit->hit.instID_0);
        Assert.Equal(1u, rayhit->hit.instPrimID_0);
        Assert.Equal(1f, rayhit->ray.tfar, 5);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    public void PacketIntersection_NativeWritesPreserveGuardsAndMisses(int width)
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        var geometryId = scene.AttachGeometry(geometry);
        scene.Commit();
        var type = width == 4 ? typeof(RTCRayHit4) : width == 8 ? typeof(RTCRayHit8) : typeof(RTCRayHit16);
        using var buffer = new GuardedBuffer(Marshal.SizeOf(type), width * 4);
        using var validBuffer = new GuardedBuffer(width * sizeof(int), width * 4);
        var floats = (float*)buffer.Pointer;
        var words = (uint*)buffer.Pointer;
        var valid = (int*)validBuffer.Pointer;
        for (int i = 0; i < width; i++)
        {
            floats[i] = floats[width + i] = i < width / 2 ? 0.25f : 5;
            floats[2 * width + i] = 1;
            floats[6 * width + i] = -1;
            floats[8 * width + i] = 100;
            words[9 * width + i] = uint.MaxValue;
            for (int field = 5; field <= 8; field++) words[(12 + field) * width + i] = uint.MaxValue;
            valid[i] = -1;
        }
        var args = new RTCIntersectArguments { flags = RTCRayQueryFlags.Coherent, feature_mask = uint.MaxValue };
        if (width == 4) EmbreeAPI.rtcIntersect4(valid, scene.Handle, (RTCRayHit4*)buffer.Pointer, &args);
        else if (width == 8) EmbreeAPI.rtcIntersect8(valid, scene.Handle, (RTCRayHit8*)buffer.Pointer, &args);
        else EmbreeAPI.rtcIntersect16(valid, scene.Handle, (RTCRayHit16*)buffer.Pointer, &args);
        Assert.False(device.CheckError("guarded packet intersection"));
        buffer.AssertGuards();
        validBuffer.AssertGuards();
        for (int i = 0; i < width; i++)
            Assert.Equal(i < width / 2 ? geometryId : uint.MaxValue, words[18 * width + i]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PointQuery_NativeCallbackAndContextStayWithinBuffers(bool shrinkRadius)
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(geometry);
        scene.Commit();
        using var queryBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQuery>(), 16);
        using var contextBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQueryContext>(), 16);
        var query = (RTCPointQuery*)queryBuffer.Pointer;
        *query = new RTCPointQuery { p = new V3f(0.25f, 0.25f, 1), radius = 100 };
        var context = (RTCPointQueryContext*)contextBuffer.Pointer;
        EmbreeAPI.rtcInitPointQueryContext(ref *context);
        int calls = 0;
        uint observedStack = uint.MaxValue;
        RTCPointQueryFunction callback = (ref RTCPointQueryFunctionArguments args) =>
        {
            calls++;
            observedStack = ((RTCPointQueryContext*)args.context)->instStackSize;
            if (shrinkRadius) ((RTCPointQuery*)args.query)->radius = 0.5f;
            return shrinkRadius;
        };
        var changed = EmbreeAPI.rtcPointQuery(scene.Handle, query, context,
            Marshal.GetFunctionPointerForDelegate(callback), IntPtr.Zero);
        GC.KeepAlive(callback);
        queryBuffer.AssertGuards();
        contextBuffer.AssertGuards();
        Assert.False(device.CheckError("guarded point query"));
        Assert.True(calls > 0);
        Assert.Equal(0u, observedStack);
        Assert.Equal(shrinkRadius, changed);
        Assert.Equal(shrinkRadius ? 0.5f : 100f, query->radius);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void PointQuery_ReturnsWhatCallbackReportsNotWhetherRadiusChanged(bool callbackResult, bool shrinkRadius)
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(geometry);
        scene.Commit();
        RTCPointQueryFunction callback = (ref RTCPointQueryFunctionArguments args) =>
        {
            if (shrinkRadius) ((RTCPointQuery*)args.query)->radius = 0.5f;
            return callbackResult;
        };
        Assert.Equal(callbackResult, Collision.PointQuery(scene, new V3f(0.25f, 0.25f, 1), 100, callback, IntPtr.Zero));
        var points = new[] { new V3f(0.25f, 0.25f, 1), new V3f(0.5f, 0.25f, 1), new V3f(0.25f, 0.5f, 1), new V3f(0.1f, 0.1f, 1) };
        Assert.Equal(callbackResult, Collision.PointQuery4(scene, points, packetRadii, callback, new IntPtr[4]));
        Assert.False(device.CheckError("point query return value"));
    }

    [Fact]
    public void PointQueryPacket_UsesPerLanePointersAndPreservesGuards()
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(geometry);
        scene.Commit();
        using var queryBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQuery4>(), 16);
        using var contextBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQueryContext>(), 16);
        using var validBuffer = new GuardedBuffer(4 * sizeof(int), 16);
        using var userBuffer = new GuardedBuffer(4 * IntPtr.Size, 16);
        var query = (RTCPointQuery4*)queryBuffer.Pointer;
        var context = (RTCPointQueryContext*)contextBuffer.Pointer;
        var valid = (int*)validBuffer.Pointer;
        var users = (IntPtr*)userBuffer.Pointer;
        EmbreeAPI.rtcInitPointQueryContext(ref *context);
        var seen = new bool[4];
        for (int i = 0; i < 4; i++)
        {
            query->x[i] = query->y[i] = 0.25f;
            query->z[i] = 1;
            query->radius[i] = 100;
            valid[i] = -1;
            users[i] = (IntPtr)(i + 1);
        }
        RTCPointQueryFunction callback = (ref RTCPointQueryFunctionArguments args) =>
        {
            var index = args.userPtr.ToInt32() - 1;
            if (index >= 0 && index < 4) seen[index] = true;
            ((RTCPointQuery*)args.query)->radius = 0.5f;
            return true;
        };
        var changed = EmbreeAPI.rtcPointQuery4(valid, scene.Handle, query, context,
            Marshal.GetFunctionPointerForDelegate(callback), users);
        GC.KeepAlive(callback);
        queryBuffer.AssertGuards(); contextBuffer.AssertGuards(); validBuffer.AssertGuards(); userBuffer.AssertGuards();
        Assert.False(device.CheckError("guarded point-query packet"));
        Assert.True(changed);
        Assert.All(seen, value => Assert.True(value));
        for (int i = 0; i < 4; i++) Assert.Equal(0.5f, query->radius[i]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InstancedPointQuery_NativeContextTracksInstanceAndPrimitive(bool useArray)
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var child = new Scene(device, RTCBuildQuality.High, false);
        child.AttachGeometry(geometry);
        child.Commit();
        using var array = useArray ? new InstanceArray(device, child, 2) : null;
        using var instance = useArray ? null : new InstanceGeometry(device, geometry, Affine3f.Translation(2, 0, 0));
        if (array != null)
        {
            array.SetTransformBuffer(new[] { Affine3f.Identity, Affine3f.Translation(2, 0, 0) });
            array.Commit();
        }
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        var instanceId = scene.AttachGeometry((EmbreeGeometry)array ?? instance);
        scene.Commit();
        using var queryBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQuery>(), 16);
        using var contextBuffer = new GuardedBuffer(Marshal.SizeOf<RTCPointQueryContext>(), 16);
        var query = (RTCPointQuery*)queryBuffer.Pointer;
        *query = new RTCPointQuery { p = new V3f(2.25f, 0.25f, 1), radius = 1.1f };
        var context = (RTCPointQueryContext*)contextBuffer.Pointer;
        EmbreeAPI.rtcInitPointQueryContext(ref *context);
        uint observedStack = 0, observedInstance = uint.MaxValue, observedPrimitive = uint.MaxValue;
        RTCPointQueryFunction callback = (ref RTCPointQueryFunctionArguments args) =>
        {
            var nativeContext = (RTCPointQueryContext*)args.context;
            observedStack = nativeContext->instStackSize;
            observedInstance = nativeContext->instID;
            observedPrimitive = nativeContext->instPrimID;
            ((RTCPointQuery*)args.query)->radius = 1;
            return true;
        };
        Assert.True(EmbreeAPI.rtcPointQuery(scene.Handle, query, context,
            Marshal.GetFunctionPointerForDelegate(callback), IntPtr.Zero));
        GC.KeepAlive(callback);
        queryBuffer.AssertGuards(); contextBuffer.AssertGuards();
        Assert.Equal(1u, observedStack);
        Assert.Equal(instanceId, observedInstance);
        Assert.Equal(useArray ? 1u : 0u, observedPrimitive);
        Assert.Equal(0u, context->instStackSize);
        Assert.False(device.CheckError("guarded instanced point query"));
    }

    private static RTCQuaternionDecomposition* AlignedDecomposition(byte* buffer) =>
        (RTCQuaternionDecomposition*)(((nuint)buffer + 15u) & ~(nuint)15u);

    [Fact]
    public void NativeQuaternionTransform_RejectsMisalignedDecomposition()
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var instance = new InstanceGeometry(device, geometry, Affine3f.Identity);
        var buffer = stackalloc byte[sizeof(RTCQuaternionDecomposition) + 32];
        var misaligned = (RTCQuaternionDecomposition*)((byte*)AlignedDecomposition(buffer) + 4);
        var handle = instance.Handle;
        Assert.Throws<InvalidOperationException>(() => EmbreeAPI.rtcSetGeometryTransformQuaternion(handle, 0, misaligned));
        Assert.False(device.CheckError("rejected misaligned quaternion decomposition"));
    }

    [Fact]
    public void NativeQuaternionTransform_ReceivesAlignedDecompositionPointer()
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var instance = new InstanceGeometry(device, geometry, Affine3f.Identity);
        var buffer = stackalloc byte[sizeof(RTCQuaternionDecomposition) + 15];
        var decomposition = AlignedDecomposition(buffer);
        *decomposition = new RTCQuaternionDecomposition
        {
            scale = new V3f(1, 1, 1), quaterinion = new V4f(1, 0, 0, 0), translation = new V3f(2, 0, 0),
        };
        EmbreeAPI.rtcSetGeometryTransformQuaternion(instance.Handle, 0, decomposition);
        instance.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(instance);
        scene.Commit();
        var hit = new RayHit();
        Assert.True(scene.Intersect(new V3f(2.25f, 0.25f, 1), new V3f(0, 0, -1), ref hit));
        Assert.Equal(1f, hit.T, 5);
        Assert.False(device.CheckError("quaternion pointer ABI"));
    }

    [Fact]
    public void ArgumentFilters_RejectHitsAndOcclusionAcrossCollection()
    {
        using var device = new Device();
        using var geometry = Triangle(device);
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        scene.AttachGeometry(geometry);
        scene.Commit();
        int calls = 0;
        RTCFilterFunction filter = args =>
        {
            GC.Collect();
            calls++;
            args->valid[0] = 0;
        };
        var hit = new RayHit();
        var origin = new V3f(0.25f, 0.25f, 1);
        var direction = new V3f(0, 0, -1);
        Assert.False(scene.Intersect(origin, direction, ref hit, filter: filter));
        Assert.False(scene.Occluded(origin, direction, filter: filter));
        Assert.True(calls >= 2);
    }
}
