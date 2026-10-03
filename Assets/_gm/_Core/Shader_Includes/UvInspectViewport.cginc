#ifndef SPZ_UV_INSPECT_VIEWPORT
#define SPZ_UV_INSPECT_VIEWPORT

// Must match PreviewWithWireframe.shader get_uv_pos + viewport [0,1] (same globals as UserCameras_MGR.PushUvInspectShaderGlobals).
float _GLOBAL_WarpIntoUVSpace01;
float _GLOBAL_inv_cameraAspect01;
float4 _GLOBAL_InspectUV_Navigate;

float2 SPZ_MeshUvToViewport01(float2 uv)
{
	float2 flippedUV = float2(uv.x * _GLOBAL_inv_cameraAspect01, 1.0 - uv.y);
	float offsetX = (1.0 - _GLOBAL_inv_cameraAspect01) * 0.5;
	flippedUV.x += offsetX;
	flippedUV += _GLOBAL_InspectUV_Navigate.xy;
	float2 clipUV = flippedUV * 2.0 - 1.0;
	float zoom = max(_GLOBAL_InspectUV_Navigate.z, 1e-4);
	clipUV /= zoom;
	return float2(clipUV.x * 0.5 + 0.5, clipUV.y * 0.5 + 0.5);
}

// Brush stamps use viewport [0,1]; mesh preview morphs into UV layout via _GLOBAL_WarpIntoUVSpace01.
void SPZ_ApplyUvInspectBrushFragCoords(
	float2 meshUv,
	float warp01,
	float4 fragScreenSpaceUV,
	inout float2 fragPaintUV,
	inout float isInFront,
	inout float notObscured,
	inout float depthFalloff)
{
	if (warp01 <= 0.001)
		return;
	float2 uvLayout = SPZ_MeshUvToViewport01(meshUv);
	fragPaintUV = lerp(fragPaintUV, uvLayout, warp01);
	// Full UV inspect: paint on a flat sheet — drop 3D depth/occlusion that causes "draped on body" hits.
	float flat2d = saturate((warp01 - 0.5) * 2.0);
	isInFront = lerp(isInFront, 1.0, flat2d);
	notObscured = lerp(notObscured, 1.0, flat2d);
	depthFalloff = lerp(depthFalloff, 1.0, flat2d);
}

#endif
