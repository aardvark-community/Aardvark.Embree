// Native compiler is the source of truth for sizeof/offsetof, including padding.
#include <embree4/rtcore.h>
#include <embree4/rtcore_builder.h>
#include <cstddef>
#include <iostream>

#define SIZE(T) std::cout << "sizeof." #T "=" << sizeof(T) << '\n'
#define OFFSET(T, F) std::cout << "offsetof." #T "." #F "=" << offsetof(T, F) << '\n'
#define VALUE(V) std::cout << #V "=" << (V) << '\n'
#define PACKET(N) \
  SIZE(RTCRay##N); SIZE(RTCHit##N); SIZE(RTCRayHit##N); SIZE(RTCPointQuery##N); \
  OFFSET(RTCRay##N, org_x); OFFSET(RTCRay##N, tnear); OFFSET(RTCRay##N, dir_x); \
  OFFSET(RTCRay##N, org_y); OFFSET(RTCRay##N, org_z); \
  OFFSET(RTCRay##N, dir_y); OFFSET(RTCRay##N, dir_z); \
  OFFSET(RTCRay##N, time); OFFSET(RTCRay##N, tfar); OFFSET(RTCRay##N, mask); \
  OFFSET(RTCRay##N, id); OFFSET(RTCRay##N, flags); \
  OFFSET(RTCHit##N, Ng_x); OFFSET(RTCHit##N, Ng_y); OFFSET(RTCHit##N, Ng_z); \
  OFFSET(RTCHit##N, u); OFFSET(RTCHit##N, v); OFFSET(RTCHit##N, primID); \
  OFFSET(RTCHit##N, geomID); OFFSET(RTCHit##N, instID); OFFSET(RTCHit##N, instPrimID); \
  OFFSET(RTCRayHit##N, ray); OFFSET(RTCRayHit##N, hit); \
  OFFSET(RTCPointQuery##N, x); OFFSET(RTCPointQuery##N, y); OFFSET(RTCPointQuery##N, z); \
  OFFSET(RTCPointQuery##N, time); OFFSET(RTCPointQuery##N, radius)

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
  OFFSET(RTCBounds, lower_x); OFFSET(RTCBounds, upper_x);
  OFFSET(RTCLinearBounds, bounds0); OFFSET(RTCLinearBounds, bounds1);
  OFFSET(RTCRay, org_x); OFFSET(RTCRay, tnear); OFFSET(RTCRay, dir_x); OFFSET(RTCRay, time);
  OFFSET(RTCRay, tfar); OFFSET(RTCRay, mask); OFFSET(RTCRay, id); OFFSET(RTCRay, flags);
  OFFSET(RTCHit, Ng_x); OFFSET(RTCHit, u); OFFSET(RTCHit, primID); OFFSET(RTCHit, geomID);
  OFFSET(RTCHit, instID); OFFSET(RTCHit, instPrimID);
  OFFSET(RTCRayHit, ray); OFFSET(RTCRayHit, hit);
  OFFSET(RTCPointQuery, x); OFFSET(RTCPointQuery, time); OFFSET(RTCPointQuery, radius);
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
  OFFSET(RTCQuaternionDecomposition, scale_x); OFFSET(RTCQuaternionDecomposition, skew_xy);
  OFFSET(RTCQuaternionDecomposition, shift_x); OFFSET(RTCQuaternionDecomposition, quaternion_r);
  OFFSET(RTCQuaternionDecomposition, translation_x);
  OFFSET(RTCFilterFunctionNArguments, valid);
  OFFSET(RTCFilterFunctionNArguments, geometryUserPtr);
  OFFSET(RTCFilterFunctionNArguments, context);
  OFFSET(RTCFilterFunctionNArguments, ray);
  OFFSET(RTCFilterFunctionNArguments, hit);
  OFFSET(RTCFilterFunctionNArguments, N);
  OFFSET(RTCIntersectFunctionNArguments, valid);
  OFFSET(RTCIntersectFunctionNArguments, geometryUserPtr);
  OFFSET(RTCIntersectFunctionNArguments, primID);
  OFFSET(RTCIntersectFunctionNArguments, context);
  OFFSET(RTCIntersectFunctionNArguments, rayhit);
  OFFSET(RTCIntersectFunctionNArguments, N);
  OFFSET(RTCIntersectFunctionNArguments, geomID);
  OFFSET(RTCOccludedFunctionNArguments, valid);
  OFFSET(RTCOccludedFunctionNArguments, geometryUserPtr);
  OFFSET(RTCOccludedFunctionNArguments, primID);
  OFFSET(RTCOccludedFunctionNArguments, context);
  OFFSET(RTCOccludedFunctionNArguments, ray);
  OFFSET(RTCOccludedFunctionNArguments, N);
  OFFSET(RTCOccludedFunctionNArguments, geomID);
  OFFSET(RTCCollision, geomID0);
  OFFSET(RTCCollision, primID0);
  OFFSET(RTCCollision, geomID1);
  OFFSET(RTCCollision, primID1);
  OFFSET(RTCDisplacementFunctionNArguments, geometryUserPtr);
  OFFSET(RTCDisplacementFunctionNArguments, geometry);
  OFFSET(RTCDisplacementFunctionNArguments, primID);
  OFFSET(RTCDisplacementFunctionNArguments, timeStep);
  OFFSET(RTCDisplacementFunctionNArguments, u);
  OFFSET(RTCDisplacementFunctionNArguments, v);
  OFFSET(RTCDisplacementFunctionNArguments, Ng_x);
  OFFSET(RTCDisplacementFunctionNArguments, Ng_y);
  OFFSET(RTCDisplacementFunctionNArguments, Ng_z);
  OFFSET(RTCDisplacementFunctionNArguments, P_x);
  OFFSET(RTCDisplacementFunctionNArguments, P_y);
  OFFSET(RTCDisplacementFunctionNArguments, P_z);
  OFFSET(RTCDisplacementFunctionNArguments, N);
  OFFSET(RTCBuildPrimitive, lower_x);
  OFFSET(RTCBuildPrimitive, lower_y);
  OFFSET(RTCBuildPrimitive, lower_z);
  OFFSET(RTCBuildPrimitive, geomID);
  OFFSET(RTCBuildPrimitive, upper_x);
  OFFSET(RTCBuildPrimitive, upper_y);
  OFFSET(RTCBuildPrimitive, upper_z);
  OFFSET(RTCBuildPrimitive, primID);
  OFFSET(RTCBuildArguments, byteSize);
  OFFSET(RTCBuildArguments, buildQuality);
  OFFSET(RTCBuildArguments, buildFlags);
  OFFSET(RTCBuildArguments, maxBranchingFactor);
  OFFSET(RTCBuildArguments, maxDepth);
  OFFSET(RTCBuildArguments, sahBlockSize);
  OFFSET(RTCBuildArguments, minLeafSize);
  OFFSET(RTCBuildArguments, maxLeafSize);
  OFFSET(RTCBuildArguments, traversalCost);
  OFFSET(RTCBuildArguments, intersectionCost);
  OFFSET(RTCBuildArguments, bvh);
  OFFSET(RTCBuildArguments, primitives);
  OFFSET(RTCBuildArguments, primitiveCount);
  OFFSET(RTCBuildArguments, primitiveArrayCapacity);
  OFFSET(RTCBuildArguments, createNode);
  OFFSET(RTCBuildArguments, setNodeChildren);
  OFFSET(RTCBuildArguments, setNodeBounds);
  OFFSET(RTCBuildArguments, createLeaf);
  OFFSET(RTCBuildArguments, splitPrimitive);
  OFFSET(RTCBuildArguments, buildProgress);
  OFFSET(RTCBuildArguments, userPtr);
  PACKET(4); PACKET(8); PACKET(16);
}
