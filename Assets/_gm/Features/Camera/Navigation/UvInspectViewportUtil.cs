using UnityEngine;

namespace spz {

	/// <summary>CPU mirror of <c>UvInspectViewport.cginc</c> for smudge readback and other non-shader paths.</summary>
	public static class UvInspectViewportUtil {
		public static bool ShouldUseFlatUvSampling(float warpIntoUv01) => warpIntoUv01 > 0.5f;

		public static bool TryViewport01ToMeshUv(Vector2 viewport01, float invCameraAspect01, Vector4 inspectUvNavigate, out Vector2 meshUv) {
			meshUv = default;
			if (invCameraAspect01 < 1e-6f)
				return false;
			Vector2 clip = viewport01 * 2f - Vector2.one;
			float zoom = Mathf.Max(inspectUvNavigate.z, 1e-4f);
			clip /= zoom;
			Vector2 flipped = (clip + Vector2.one) * 0.5f;
			flipped -= new Vector2(inspectUvNavigate.x, inspectUvNavigate.y);
			float offsetX = (1f - invCameraAspect01) * 0.5f;
			flipped.x -= offsetX;
			meshUv.x = flipped.x / invCameraAspect01;
			meshUv.y = 1f - flipped.y;
			return true;
		}

		public static bool TryViewport01ToAccumTexel(Vector2 viewport01, RenderUdims accum, float invCameraAspect01, Vector4 inspectUvNavigate,
			out int slice, out int px, out int py) {
			slice = 0;
			px = py = 0;
			if (accum?.texArray == null || accum.udims_sectors == null || accum.udims_sectors.Count == 0)
				return false;
			if (!TryViewport01ToMeshUv(viewport01, invCameraAspect01, inspectUvNavigate, out Vector2 uv))
				return false;

			int sx = Mathf.Max(0, Mathf.CeilToInt(uv.x) - 1);
			int sy = Mathf.Max(0, Mathf.CeilToInt(uv.y) - 1);
			float uLoc = Mathf.Repeat(uv.x - sx, 1f);
			float vLoc = Mathf.Repeat(uv.y - sy, 1f);
			var targetSector = new UDIM_Sector(sx, sy);
			slice = 0;
			bool foundSector = false;
			for (int i = 0; i < accum.udims_sectors.Count; i++) {
				var sec = accum.udims_sectors[i];
				if (sec.x == targetSector.x && sec.y == targetSector.y) {
					slice = i;
					foundSector = true;
					break;
				}
			}
			if (!foundSector || slice < 0 || slice >= accum.texArray.volumeDepth)
				return false;
			px = Mathf.Clamp((int)(uLoc * accum.width), 0, accum.width - 1);
			py = Mathf.Clamp((int)(vLoc * accum.height), 0, accum.height - 1);
			return true;
		}
	}
}
