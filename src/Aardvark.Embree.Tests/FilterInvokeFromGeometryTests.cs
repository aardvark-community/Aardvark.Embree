using Aardvark.Base;
using System;
using System.Runtime.InteropServices;
using Xunit;

namespace Aardvark.Embree.Tests;

/// <summary>
/// A user geometry (unit square in the z=0 plane) whose intersect and occluded callbacks hand each
/// candidate hit to the geometry's filters through rtcInvoke*FilterFromGeometry, as the Embree manual prescribes.
/// </summary>
public unsafe class FilterInvokeFromGeometryTests
{
    private static readonly V3f origin = new(0.25f, 0.25f, 1);
    private static readonly V3f direction = new(0, 0, -1);

    private static RTCHit Candidate(uint primID, uint geomID, RTCRayQueryContext* context) => new()
    {
        Ng = new V3f(0, 0, 1), uv = new V2f(0.25f, 0.25f), primID = primID, geomID = geomID,
        instID_0 = context->instID, instPrimID_0 = context->instPrimID,
    };

    private static bool TryHitSquare(RTCRay* ray, out float t)
    {
        t = -ray->org.Z / ray->dir.Z;
        var x = ray->org.X + t * ray->dir.X;
        var y = ray->org.Y + t * ray->dir.Y;
        return t >= ray->tnear && t <= ray->tfar && x >= 0 && x <= 1 && y >= 0 && y <= 1;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UserGeometry_InvokesGeometryFiltersThroughNativeArgumentPointers(bool accept)
    {
        int intersectCalls = 0, occludedCalls = 0;
        float intersectFilterT = 0, occludedFilterT = 0;
        uint intersectFilterPrimID = uint.MaxValue, occludedFilterPrimID = uint.MaxValue;
        RTCFilterFunction intersectFilter = args =>
        {
            intersectCalls++;
            intersectFilterT = ((RTCRay*)args->ray)->tfar;
            intersectFilterPrimID = ((RTCHit*)args->hit)->primID;
            if (!accept) args->valid[0] = 0;
        };
        RTCFilterFunction occludedFilter = args =>
        {
            occludedCalls++;
            occludedFilterT = ((RTCRay*)args->ray)->tfar;
            occludedFilterPrimID = ((RTCHit*)args->hit)->primID;
            if (!accept) args->valid[0] = 0;
        };

        RTCBoundsFunction bounds = args =>
        {
            args->bounds_o->lower = new V3f(0, 0, -0.1f);
            args->bounds_o->upper = new V3f(1, 1, 0.1f);
        };
        RTCIntersectFunction intersect = args =>
        {
            var rayhit = (RTCRayHit*)args->rayhit;
            if (((int*)args->valid)[0] == 0 || !TryHitSquare(&rayhit->ray, out var t)) return;
            var context = (RTCRayQueryContext*)args->context;
            var hit = Candidate(args->primID, args->geomID, context);
            var valid = -1;
            var filterArgs = new RTCFilterFunctionNArguments
            {
                valid = (uint*)&valid, geometryUserPtr = (void*)args->geometryUserPtr,
                context = context, ray = &rayhit->ray, hit = &hit, N = 1,
            };
            var previousT = rayhit->ray.tfar;
            rayhit->ray.tfar = t;
            EmbreeAPI.rtcInvokeIntersectFilterFromGeometry(args, &filterArgs);
            if (valid == -1) rayhit->hit = hit;
            else rayhit->ray.tfar = previousT;
        };
        RTCOccludedFunction occluded = args =>
        {
            var ray = (RTCRay*)args->ray;
            if (((int*)args->valid)[0] == 0 || !TryHitSquare(ray, out var t)) return;
            var context = (RTCRayQueryContext*)args->context;
            var hit = Candidate(args->primID, args->geomID, context);
            var valid = -1;
            var filterArgs = new RTCFilterFunctionNArguments
            {
                valid = (uint*)&valid, geometryUserPtr = (void*)args->geometryUserPtr,
                context = context, ray = ray, hit = &hit, N = 1,
            };
            var previousT = ray->tfar;
            ray->tfar = t;
            EmbreeAPI.rtcInvokeOccludedFilterFromGeometry(args, &filterArgs);
            ray->tfar = valid == -1 ? float.NegativeInfinity : previousT;
        };

        using var device = new Device();
        using var geometry = new UserGeometry(device, 1, bounds, intersect, occluded);
        EmbreeAPI.rtcSetGeometryIntersectFilterFunction(geometry.Handle, Marshal.GetFunctionPointerForDelegate(intersectFilter));
        EmbreeAPI.rtcSetGeometryOccludedFilterFunction(geometry.Handle, Marshal.GetFunctionPointerForDelegate(occludedFilter));
        geometry.Commit();
        using var scene = new Scene(device, RTCBuildQuality.High, false);
        var geometryId = scene.AttachGeometry(geometry);
        scene.Commit();
        Assert.False(device.CheckError("user geometry with geometry filters"));

        var rayHit = new RayHit();
        var hitFound = scene.Intersect(origin, direction, ref rayHit);
        var isOccluded = scene.Occluded(origin, direction);
        GC.KeepAlive(intersectFilter);
        GC.KeepAlive(occludedFilter);

        Assert.False(device.CheckError("filter invocation from user geometry"));
        Assert.Equal(1, intersectCalls);
        Assert.Equal(1, occludedCalls);
        Assert.Equal(1f, intersectFilterT);
        Assert.Equal(1f, occludedFilterT);
        Assert.Equal(0u, intersectFilterPrimID);
        Assert.Equal(0u, occludedFilterPrimID);
        Assert.Equal(accept, hitFound);
        Assert.Equal(accept, isOccluded);
        if (accept)
        {
            Assert.Equal(geometryId, rayHit.GeometryId);
            Assert.Equal(1f, rayHit.T);
        }
    }
}
