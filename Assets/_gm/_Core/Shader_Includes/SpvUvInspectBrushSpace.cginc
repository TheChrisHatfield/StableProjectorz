// Shared UV-inspect layout. PreviewWithWireframe places vertices with SpvUvInspectLayoutClipPos.
// Object3d brush tests strokes against ComputeScreenPos of that same clip pos, blended by warp.
// Requires UnityCG.cginc before this include.

float _GLOBAL_WarpIntoUVSpace01;
float _GLOBAL_inv_cameraAspect01;
float4 _GLOBAL_InspectUV_Navigate;

float4 SpvUvInspectLayoutClipPos(float2 meshUv) {
    float2 flippedUV = float2(meshUv.x * _GLOBAL_inv_cameraAspect01, 1.0 - meshUv.y);
    float offsetX = (1.0 - _GLOBAL_inv_cameraAspect01) * 0.5;
    flippedUV.x += offsetX;
    flippedUV += _GLOBAL_InspectUV_Navigate.xy;
    float2 clipUV = flippedUV * 2.0 - 1.0;
    float zoom = max(_GLOBAL_InspectUV_Navigate.z, 0.0001);
    clipUV /= zoom;
    return float4(clipUV.x, clipUV.y, 0.5, 1.0);
}

float4 SpvMeshUvRawToComputeScreenPos(float2 meshUvRaw) {
    return ComputeScreenPos(SpvUvInspectLayoutClipPos(meshUvRaw));
}
