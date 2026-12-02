// Native compiler is the source of truth for sizeof/offsetof, including padding.
// Every field of each checked struct is emitted, except the RTCBounds padding members
// align0/align1, which the managed struct keeps private.
#include <embree4/rtcore.h>
#include <embree4/rtcore_builder.h>
#include <cstddef>
#include <iostream>

#define SIZE(T) std::cout << "sizeof." #T "=" << sizeof(T) << '\n'
#define OFFSET(T, F) std::cout << "offsetof." #T "." #F "=" << offsetof(T, F) << '\n'
#define VALUE(V) std::cout << #V "=" << (V) << '\n'
#define RAY_FIELDS(T) \
  OFFSET(T, org_x); OFFSET(T, org_y); OFFSET(T, org_z); OFFSET(T, tnear); \
  OFFSET(T, dir_x); OFFSET(T, dir_y); OFFSET(T, dir_z); OFFSET(T, time); \
  OFFSET(T, tfar); OFFSET(T, mask); OFFSET(T, id); OFFSET(T, flags)
#define HIT_FIELDS(T) \
  OFFSET(T, Ng_x); OFFSET(T, Ng_y); OFFSET(T, Ng_z); OFFSET(T, u); OFFSET(T, v); \
  OFFSET(T, primID); OFFSET(T, geomID); OFFSET(T, instID); OFFSET(T, instPrimID)
#define RAYHIT_FIELDS(T) OFFSET(T, ray); OFFSET(T, hit)
#define POINT_QUERY_FIELDS(T) \
  OFFSET(T, x); OFFSET(T, y); OFFSET(T, z); OFFSET(T, time); OFFSET(T, radius)
#define PACKET(N) \
  SIZE(RTCRay##N); SIZE(RTCHit##N); SIZE(RTCRayHit##N); SIZE(RTCPointQuery##N); \
  RAY_FIELDS(RTCRay##N); HIT_FIELDS(RTCHit##N); RAYHIT_FIELDS(RTCRayHit##N); \
  POINT_QUERY_FIELDS(RTCPointQuery##N)

int main()
{
  VALUE(RTC_VERSION); VALUE(RTC_MAX_INSTANCE_LEVEL_COUNT); VALUE(RTC_MIN_WIDTH);
  VALUE(RTC_RAY_QUERY_FLAG_NONE); VALUE(RTC_RAY_QUERY_FLAG_INCOHERENT);
  VALUE(RTC_RAY_QUERY_FLAG_COHERENT); VALUE(RTC_RAY_QUERY_FLAG_INVOKE_ARGUMENT_FILTER);
  SIZE(RTCBounds); SIZE(RTCLinearBounds); SIZE(RTCRay); SIZE(RTCHit); SIZE(RTCRayHit);
  SIZE(RTCPointQuery); SIZE(RTCPointQueryContext); SIZE(RTCRayQueryContext);
  SIZE(RTCPointQueryFunctionArguments); SIZE(RTCIntersectArguments); SIZE(RTCOccludedArguments);
  SIZE(RTCFilterFunctionNArguments); SIZE(RTCIntersectFunctionNArguments); SIZE(RTCOccludedFunctionNArguments);
  SIZE(RTCQuaternionDecomposition); SIZE(RTCCollision); SIZE(RTCDisplacementFunctionNArguments);
  SIZE(RTCBuildPrimitive); SIZE(RTCBuildArguments);
  SIZE(RTCInterpolateArguments); SIZE(RTCInterpolateNArguments);

  OFFSET(RTCBounds, lower_x); OFFSET(RTCBounds, lower_y); OFFSET(RTCBounds, lower_z);
  OFFSET(RTCBounds, upper_x); OFFSET(RTCBounds, upper_y); OFFSET(RTCBounds, upper_z);
  OFFSET(RTCLinearBounds, bounds0); OFFSET(RTCLinearBounds, bounds1);
  RAY_FIELDS(RTCRay);
  HIT_FIELDS(RTCHit);
  RAYHIT_FIELDS(RTCRayHit);
  POINT_QUERY_FIELDS(RTCPointQuery);
  OFFSET(RTCPointQueryContext, world2inst); OFFSET(RTCPointQueryContext, inst2world);
  OFFSET(RTCPointQueryContext, instID); OFFSET(RTCPointQueryContext, instPrimID); OFFSET(RTCPointQueryContext, instStackSize);
  OFFSET(RTCRayQueryContext, instID); OFFSET(RTCRayQueryContext, instPrimID);
  OFFSET(RTCPointQueryFunctionArguments, query); OFFSET(RTCPointQueryFunctionArguments, userPtr);
  OFFSET(RTCPointQueryFunctionArguments, primID); OFFSET(RTCPointQueryFunctionArguments, geomID);
  OFFSET(RTCPointQueryFunctionArguments, context); OFFSET(RTCPointQueryFunctionArguments, similarityScale);
  OFFSET(RTCIntersectArguments, flags); OFFSET(RTCIntersectArguments, feature_mask);
  OFFSET(RTCIntersectArguments, context); OFFSET(RTCIntersectArguments, filter); OFFSET(RTCIntersectArguments, intersect);
  OFFSET(RTCOccludedArguments, flags); OFFSET(RTCOccludedArguments, feature_mask);
  OFFSET(RTCOccludedArguments, context); OFFSET(RTCOccludedArguments, filter); OFFSET(RTCOccludedArguments, occluded);
  OFFSET(RTCQuaternionDecomposition, scale_x); OFFSET(RTCQuaternionDecomposition, scale_y);
  OFFSET(RTCQuaternionDecomposition, scale_z); OFFSET(RTCQuaternionDecomposition, skew_xy);
  OFFSET(RTCQuaternionDecomposition, skew_xz); OFFSET(RTCQuaternionDecomposition, skew_yz);
  OFFSET(RTCQuaternionDecomposition, shift_x); OFFSET(RTCQuaternionDecomposition, shift_y);
  OFFSET(RTCQuaternionDecomposition, shift_z); OFFSET(RTCQuaternionDecomposition, quaternion_r);
  OFFSET(RTCQuaternionDecomposition, quaternion_i); OFFSET(RTCQuaternionDecomposition, quaternion_j);
  OFFSET(RTCQuaternionDecomposition, quaternion_k); OFFSET(RTCQuaternionDecomposition, translation_x);
  OFFSET(RTCQuaternionDecomposition, translation_y); OFFSET(RTCQuaternionDecomposition, translation_z);
  OFFSET(RTCFilterFunctionNArguments, valid); OFFSET(RTCFilterFunctionNArguments, geometryUserPtr);
  OFFSET(RTCFilterFunctionNArguments, context); OFFSET(RTCFilterFunctionNArguments, ray);
  OFFSET(RTCFilterFunctionNArguments, hit); OFFSET(RTCFilterFunctionNArguments, N);
  OFFSET(RTCIntersectFunctionNArguments, valid); OFFSET(RTCIntersectFunctionNArguments, geometryUserPtr);
  OFFSET(RTCIntersectFunctionNArguments, primID); OFFSET(RTCIntersectFunctionNArguments, context);
  OFFSET(RTCIntersectFunctionNArguments, rayhit); OFFSET(RTCIntersectFunctionNArguments, N);
  OFFSET(RTCIntersectFunctionNArguments, geomID);
  OFFSET(RTCOccludedFunctionNArguments, valid); OFFSET(RTCOccludedFunctionNArguments, geometryUserPtr);
  OFFSET(RTCOccludedFunctionNArguments, primID); OFFSET(RTCOccludedFunctionNArguments, context);
  OFFSET(RTCOccludedFunctionNArguments, ray); OFFSET(RTCOccludedFunctionNArguments, N);
  OFFSET(RTCOccludedFunctionNArguments, geomID);
  OFFSET(RTCCollision, geomID0); OFFSET(RTCCollision, primID0);
  OFFSET(RTCCollision, geomID1); OFFSET(RTCCollision, primID1);
  OFFSET(RTCDisplacementFunctionNArguments, geometryUserPtr); OFFSET(RTCDisplacementFunctionNArguments, geometry);
  OFFSET(RTCDisplacementFunctionNArguments, primID); OFFSET(RTCDisplacementFunctionNArguments, timeStep);
  OFFSET(RTCDisplacementFunctionNArguments, u); OFFSET(RTCDisplacementFunctionNArguments, v);
  OFFSET(RTCDisplacementFunctionNArguments, Ng_x); OFFSET(RTCDisplacementFunctionNArguments, Ng_y);
  OFFSET(RTCDisplacementFunctionNArguments, Ng_z); OFFSET(RTCDisplacementFunctionNArguments, P_x);
  OFFSET(RTCDisplacementFunctionNArguments, P_y); OFFSET(RTCDisplacementFunctionNArguments, P_z);
  OFFSET(RTCDisplacementFunctionNArguments, N);
  OFFSET(RTCBuildPrimitive, lower_x); OFFSET(RTCBuildPrimitive, lower_y); OFFSET(RTCBuildPrimitive, lower_z);
  OFFSET(RTCBuildPrimitive, geomID);
  OFFSET(RTCBuildPrimitive, upper_x); OFFSET(RTCBuildPrimitive, upper_y); OFFSET(RTCBuildPrimitive, upper_z);
  OFFSET(RTCBuildPrimitive, primID);
  OFFSET(RTCBuildArguments, byteSize); OFFSET(RTCBuildArguments, buildQuality); OFFSET(RTCBuildArguments, buildFlags);
  OFFSET(RTCBuildArguments, maxBranchingFactor); OFFSET(RTCBuildArguments, maxDepth);
  OFFSET(RTCBuildArguments, sahBlockSize); OFFSET(RTCBuildArguments, minLeafSize); OFFSET(RTCBuildArguments, maxLeafSize);
  OFFSET(RTCBuildArguments, traversalCost); OFFSET(RTCBuildArguments, intersectionCost);
  OFFSET(RTCBuildArguments, bvh); OFFSET(RTCBuildArguments, primitives);
  OFFSET(RTCBuildArguments, primitiveCount); OFFSET(RTCBuildArguments, primitiveArrayCapacity);
  OFFSET(RTCBuildArguments, createNode); OFFSET(RTCBuildArguments, setNodeChildren);
  OFFSET(RTCBuildArguments, setNodeBounds); OFFSET(RTCBuildArguments, createLeaf);
  OFFSET(RTCBuildArguments, splitPrimitive); OFFSET(RTCBuildArguments, buildProgress);
  OFFSET(RTCBuildArguments, userPtr);
  OFFSET(RTCInterpolateArguments, geometry); OFFSET(RTCInterpolateArguments, primID);
  OFFSET(RTCInterpolateArguments, u); OFFSET(RTCInterpolateArguments, v);
  OFFSET(RTCInterpolateArguments, bufferType); OFFSET(RTCInterpolateArguments, bufferSlot);
  OFFSET(RTCInterpolateArguments, P); OFFSET(RTCInterpolateArguments, dPdu); OFFSET(RTCInterpolateArguments, dPdv);
  OFFSET(RTCInterpolateArguments, ddPdudu); OFFSET(RTCInterpolateArguments, ddPdvdv);
  OFFSET(RTCInterpolateArguments, ddPdudv); OFFSET(RTCInterpolateArguments, valueCount);
  OFFSET(RTCInterpolateNArguments, geometry); OFFSET(RTCInterpolateNArguments, valid);
  OFFSET(RTCInterpolateNArguments, primIDs); OFFSET(RTCInterpolateNArguments, u); OFFSET(RTCInterpolateNArguments, v);
  OFFSET(RTCInterpolateNArguments, N); OFFSET(RTCInterpolateNArguments, bufferType);
  OFFSET(RTCInterpolateNArguments, bufferSlot); OFFSET(RTCInterpolateNArguments, P);
  OFFSET(RTCInterpolateNArguments, dPdu); OFFSET(RTCInterpolateNArguments, dPdv);
  OFFSET(RTCInterpolateNArguments, ddPdudu); OFFSET(RTCInterpolateNArguments, ddPdvdv);
  OFFSET(RTCInterpolateNArguments, ddPdudv); OFFSET(RTCInterpolateNArguments, valueCount);
  PACKET(4); PACKET(8); PACKET(16);
}
