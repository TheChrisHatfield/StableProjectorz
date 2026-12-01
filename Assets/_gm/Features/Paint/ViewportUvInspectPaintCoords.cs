using System.Collections.Generic;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Valve between SD 3D viewport brush space and UV-inspect layout space.
	/// Stroke endpoints stay in main-viewport 0–1; <see cref="Object3d_BrushShader"/> lerps each texel's
	/// test position with <c>_GLOBAL_WarpIntoUVSpace01</c> via <c>SpvUvInspectBrushSpace.cginc</c>.
	/// CPU helpers here mirror the same layout math for smudge / value-assist picking.
	/// </summary>
	public static class ViewportUvInspectPaintCoords {

		public const float FullUvLayoutWarpThreshold = 0.999f;

		public static bool RoutesBrushThroughUvLayoutSpace {
			get {
				var dims = DimensionMode_MGR.instance;
				if (dims == null || dims._dimensionMode != DimensionMode.dim_uv)
					return false;
				return GetWarp01() > 0.001f;
			}
		}

		public static float GetWarp01() {
			var warp = UserCameras_UV_warp_Helper.instance;
			return warp != null ? warp.warp_into_uv01 : 0f;
		}

		public static Vector4 GetInspectNavigate() {
			var cams = UserCameras_MGR.instance;
			return cams != null ? cams.GetInspectUvNavigate() : new Vector4(0f, 0f, 1f, 1f);
		}

		public static float GetInvCameraAspect01() {
			var cam = UserCameras_MGR.instance?._curr_viewCamera?.myCamera;
			if (cam == null) return 1f;
			return 1f / Mathf.Max(0.0001f, cam.aspect);
		}

		/// <summary>Push UV-inspect globals onto a brush material (also set globally each frame by UserCameras_MGR).</summary>
		public static void EnsureBrushShaderGlobals(Material brushMaterial) {
			if (brushMaterial == null) return;
			float warp = GetWarp01();
			brushMaterial.SetFloat("_GLOBAL_WarpIntoUVSpace01", warp);
			brushMaterial.SetFloat("_GLOBAL_inv_cameraAspect01", GetInvCameraAspect01());
			brushMaterial.SetVector("_GLOBAL_InspectUV_Navigate", GetInspectNavigate());
		}

		/// <summary>
		/// Called from <see cref="MaskPainter"/> before stroke uniforms are written.
		/// Endpoints are already in main-viewport 0–1 — no remap needed when the shader matches layout warp.
		/// </summary>
		public static void PrepareBrushStrokeCoords(ref Vector2 prevViewport01, ref Vector2 currViewport01) {
			if (!RoutesBrushThroughUvLayoutSpace)
				return;
			prevViewport01.x = Mathf.Clamp01(prevViewport01.x);
			prevViewport01.y = Mathf.Clamp01(prevViewport01.y);
			currViewport01.x = Mathf.Clamp01(currViewport01.x);
			currViewport01.y = Mathf.Clamp01(currViewport01.y);
		}

		/// <summary>Forward: mesh UV (with UDIM offsets) → viewport 0–1, same as SpvGetUvLayoutClipPos + ComputeScreenPos.</summary>
		public static Vector2 MeshUvRawToViewport01(Vector2 meshUvRaw) {
			Vector4 navigate = GetInspectNavigate();
			float invAspect = GetInvCameraAspect01();
			Vector2 flipped = new Vector2(meshUvRaw.x * invAspect, 1f - meshUvRaw.y);
			flipped.x += (1f - invAspect) * 0.5f;
			flipped += new Vector2(navigate.x, navigate.y);
			Vector2 clip = flipped * 2f - Vector2.one;
			float zoom = Mathf.Max(0.0001f, navigate.z);
			clip /= zoom;
			return new Vector2(clip.x * 0.5f + 0.5f, clip.y * 0.5f + 0.5f);
		}

		/// <summary>
		/// Local 0–1 inside a tile from <see cref="UDIMs_Helper"/>'s Ceil-then-minus-one rule.
		/// An exact integer (UV 1 stays on tile 0) must remain 1 so the sample hits that tile's
		/// far edge. <see cref="Mathf.Repeat"/> folds 1 back to 0 and picks the opposite texel.
		/// </summary>
		public static float UdimLocal01(float meshUvComponent, int tile) {
			float local = meshUvComponent - tile;
			if (local <= 0f) return 0f;
			if (local >= 1f) return 1f;
			return local;
		}

		/// <summary>
		/// Same AABB as <c>RenderUdims.Init_Udim_shaderCoords</c> / <c>uv_to_renderTargIX</c>:
		/// overlapping integer seams take the highest slice (U=1.0 → 1002 when that tile exists).
		/// </summary>
		public static int ShaderUvToSlice(Vector2 uv, IReadOnlyList<UDIM_Sector> sectors) {
			if (sectors == null || sectors.Count == 0) return -1;
			const float eps = 0.00001f;
			int index = -1;
			int found = 0;
			for (int i = 0; i < sectors.Count; i++) {
				var s = sectors[i];
				int x = s.isNonDefault ? s.x : 0;
				int y = s.isNonDefault ? s.y : 0;
				if (uv.x + 1e-8f < x - eps || uv.x > x + 1 + eps) continue;
				if (uv.y + 1e-8f < y - eps || uv.y > y + 1 + eps) continue;
				found++;
				if (i > index) index = i;
			}
			return found > 0 ? index : -1;
		}

		/// <summary>
		/// Mirrors <c>loopUV</c> in UDIM_AutoDefines.cginc: sample with the matched tile origin
		/// (1002 → subtract (1,0)), not frac() which is offset (0,0) at U=1.0.
		/// </summary>
		public static Vector2 ShaderLoopUv(Vector2 uv, IReadOnlyList<UDIM_Sector> sectors) {
			int ix = ShaderUvToSlice(uv, sectors);
			if (ix < 0) {
				float x = uv.x < 0f ? RepeatNeg(uv.x) : FracEps(uv.x);
				float y = uv.y < 0f ? RepeatNeg(uv.y) : FracEps(uv.y);
				return new Vector2(x, y);
			}
			var s = sectors[ix];
			int ox = s.isNonDefault ? s.x : 0;
			int oy = s.isNonDefault ? s.y : 0;
			return new Vector2(Mathf.Clamp01(uv.x - ox), Mathf.Clamp01(uv.y - oy));
		}

		static float FracEps(float t) => t - Mathf.Floor(Mathf.Max(0f, t - 0.000001f));

		static float RepeatNeg(float t) {
			float u = Mathf.Min(t + 0.000001f, 0f);
			return u - Mathf.Floor(u);
		}

		/// <summary>Inverse of <see cref="MeshUvRawToViewport01"/> for cursor → texel under UV inspect.</summary>
		public static bool TryViewport01ToMeshUvRaw(Vector2 viewport01, out Vector2 meshUvRaw) {
			meshUvRaw = default;
			Vector4 navigate = GetInspectNavigate();
			float invAspect = GetInvCameraAspect01();
			float zoom = Mathf.Max(0.0001f, navigate.z);
			Vector2 clip = new Vector2(viewport01.x * 2f - 1f, viewport01.y * 2f - 1f);
			clip *= zoom;
			Vector2 flipped = clip * 0.5f + Vector2.one * 0.5f;
			flipped -= new Vector2(navigate.x, navigate.y);
			float offsetX = (1f - invAspect) * 0.5f;
			flipped.x -= offsetX;
			if (invAspect < 1e-6f) return false;
			meshUvRaw.x = flipped.x / invAspect;
			meshUvRaw.y = 1f - flipped.y;
			return true;
		}

		public static bool TryViewport01ToAccumTexel(Vector2 viewport01, RenderUdims accum, out int slice, out int px, out int py) {
			slice = 0;
			px = py = 0;
			if (accum == null || accum.texArray == null || accum.udims_sectors == null || accum.udims_sectors.Count == 0)
				return false;
			// width/height 0 makes Clamp(..., 0, size-1) return -1 and the GPU read throws.
			if (accum.width < 1 || accum.height < 1)
				return false;

			if (RoutesBrushThroughUvLayoutSpace && GetWarp01() >= FullUvLayoutWarpThreshold) {
				if (!TryViewport01ToMeshUvRaw(viewport01, out Vector2 meshUv))
					return false;
				return TryMeshUvToAccumTexel(meshUv, accum, out slice, out px, out py);
			}

			var cam = UserCameras_MGR.instance?._curr_viewCamera?.myCamera;
			if (cam == null) return false;
			if (!PaintSymmetryMesh.TryPreferredRaycast(cam, viewport01, out RaycastHit hit)) return false;
			return TryMeshUvToAccumTexel(hit.textureCoord, accum, out slice, out px, out py);
		}

		public static bool TryMeshUvToAccumTexel(Vector2 meshUv, RenderUdims accum, out int slice, out int px, out int py) {
			slice = 0;
			px = py = 0;
			if (accum == null || accum.texArray == null || accum.udims_sectors == null || accum.udims_sectors.Count == 0)
				return false;
			if (accum.width < 1 || accum.height < 1)
				return false;
			slice = ShaderUvToSlice(meshUv, accum.udims_sectors);
			if (slice < 0) return false;
			Vector2 local = ShaderLoopUv(meshUv, accum.udims_sectors);
			px = Mathf.Clamp((int)(local.x * accum.width), 0, accum.width - 1);
			py = Mathf.Clamp((int)(local.y * accum.height), 0, accum.height - 1);
			return slice < accum.texArray.volumeDepth;
		}
	}
}
