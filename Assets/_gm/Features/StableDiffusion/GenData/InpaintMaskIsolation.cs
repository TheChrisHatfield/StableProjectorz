using UnityEngine;

namespace spz {

	/// <summary>
	/// Pixel decisions for the three Settings rows that share one mask:
	/// strict inpaint isolation, invert-strict-isolation (flip), and WebUI inpaint-outside-brush.
	/// Classic post-SD clamp and the Klein local composite both call this so the two hosts cannot drift.
	/// </summary>
	public static class InpaintMaskIsolation {

		/// <summary>
		/// WebUI <c>inpainting_mask_invert</c>. Background / full-white masks stay 0 (inpaint inside the mask).
		/// </summary>
		public static int WebUiInvertFlag(bool isMakingBackgrounds, bool inpaintOutsideBrush) {
			if (isMakingBackgrounds) return 0;
			return inpaintOutsideBrush ? 1 : 0;
		}

		/// <summary>
		/// Classic img2img redo (fill = Original), after SD returns.
		/// True = copy the init pixel back. Invert 0 protects outside the brush; invert 1 protects inside.
		/// Flip XORs that choice and does not change the request sent to WebUI.
		/// </summary>
		public static bool PreserveInitOnClassicRedo(byte maskR, bool webUiInpaintOutsideMask, bool flipInvertIsolationMask) {
			bool masked = maskR > 0;
			bool preserveInitForWebUi = webUiInpaintOutsideMask ? masked : !masked;
			return flipInvertIsolationMask ? !preserveInitForWebUi : preserveInitForWebUi;
		}

		/// <summary>
		/// Klein txt2img has no Neo mask. <paramref name="maskR"/> is the edit weight already complemented
		/// when <see cref="WebUiInvertFlag"/> was 1. Flip XORs that weight. Non-soft strokes are a hard mask;
		/// strict isolation only drops soft leakage at or below 0.02. Returns 0..1 blend toward the generated pixel.
		/// </summary>
		public static float KleinEditWeight(byte maskR, bool flip, bool soft, bool strictIsolation, float strength) {
			float edit01 = maskR / 255f;
			if (flip) edit01 = 1f - edit01;
			bool hardEdges = !soft || strictIsolation;
			if (hardEdges && !soft)
				edit01 = edit01 > 0f ? 1f : 0f;
			else if (hardEdges && soft)
				edit01 = edit01 > 0.02f ? edit01 : 0f;
			float s = strength < 0f ? 0f : (strength > 1f ? 1f : strength);
			return edit01 * s;
		}

		public static Color32 BlendTowardGenerated(Color32 init, Color32 generated, float w) {
			if (w <= 0f) return init;
			if (w >= 1f) return generated;
			return new Color32(
				(byte)Mathf.RoundToInt(Mathf.Lerp(init.r, generated.r, w)),
				(byte)Mathf.RoundToInt(Mathf.Lerp(init.g, generated.g, w)),
				(byte)Mathf.RoundToInt(Mathf.Lerp(init.b, generated.b, w)),
				(byte)Mathf.RoundToInt(Mathf.Lerp(init.a, generated.a, w)));
		}

		/// <summary>Complements the brush channel. Callers write the same byte into R, G, and B.</summary>
		public static byte ComplementMask(byte r) => (byte)(255 - r);

		/// <summary>
		/// Projection bakes where the with-anti-edge mask is white. That must be the side that still
		/// holds the generated pixels. WebUI invert and the post-SD flip each swap that side.
		/// <paramref name="flipAffectsResult"/> is false when classic strict isolation is off, because
		/// the flip row then leaves the WebUI image unchanged.
		/// </summary>
		public static bool ProjectionMaskShouldComplement(bool webUiInpaintOutsideMask, bool flipInvertIsolationMask, bool flipAffectsResult) {
			bool flipBake = flipAffectsResult && flipInvertIsolationMask;
			return webUiInpaintOutsideMask ^ flipBake;
		}

		/// <summary>
		/// CPU match of <c>Inpaint_UV_Mask_to_screenMask.shader</c>: Color is binary (any paint alpha → 255),
		/// No Color keeps the paint alpha (smooth). Both modes still mean R&gt;0 = the brushed region.
		/// </summary>
		public static byte ScreenMaskFromPaintAlpha(byte paintAlpha, bool noColor) {
			if (!noColor) return paintAlpha > 0 ? (byte)255 : (byte)0;
			return paintAlpha;
		}

		/// <summary>Hard redo: any brush coverage becomes a full mask so No Color feathers match Color.</summary>
		public static byte BinarizeBrushChannel(byte r) => r > 0 ? (byte)255 : (byte)0;

		/// <summary>
		/// One classic redo pixel after SD. Strict off leaves the generated pixel (OG) for Color and No Color.
		/// Strict on copies init where <see cref="PreserveInitOnClassicRedo"/> says so. Feather counts as brushed
		/// in both modes because Color binarizes and No Color still has R&gt;0.
		/// </summary>
		public static Color32 ApplyClassicRedoPixel(
			Color32 init, Color32 generated, byte paintAlpha, bool noColor,
			bool strictIsolation, bool flipInvertIsolationMask, bool inpaintOutsideBrush) {
			if (!strictIsolation) return generated;
			byte maskR = ScreenMaskFromPaintAlpha(paintAlpha, noColor);
			if (PreserveInitOnClassicRedo(maskR, inpaintOutsideBrush, flipInvertIsolationMask))
				return init;
			return generated;
		}

		/// <summary>
		/// One Klein local-redo pixel. Invert is baked into the screen mask first, then flip XORs the weight.
		/// Color feathers become a hard 0/255 mask; No Color keeps partial alpha unless the stroke is non-soft.
		/// </summary>
		public static Color32 ApplyKleinRedoPixel(
			Color32 init, Color32 generated, byte paintAlpha, bool noColor,
			bool strictIsolation, bool flipInvertIsolationMask, bool inpaintOutsideBrush,
			bool soft, float strength) {
			byte maskR = ScreenMaskFromPaintAlpha(paintAlpha, noColor);
			// Hard strokes binarize before invert so a No Color feather is the brush, same as Color.
			if (!soft) maskR = BinarizeBrushChannel(maskR);
			if (inpaintOutsideBrush) maskR = ComplementMask(maskR);
			float w = KleinEditWeight(maskR, flipInvertIsolationMask, soft, strictIsolation, strength);
			return BlendTowardGenerated(init, generated, w);
		}
	}
}
