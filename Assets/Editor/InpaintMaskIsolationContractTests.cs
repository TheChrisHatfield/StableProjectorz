using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {

	/// <summary>
	/// Headless lock for Settings rows:
	/// strict inpaint mask isolation, invert strict isolation, inpaint outside brush (WebUI invert).
	/// Pixel math is the production <see cref="InpaintMaskIsolation"/> helper. Wiring checks keep the
	/// gates (strict off = OG, flip is post-SD only, backgrounds never invert) from being deleted.
	/// </summary>
	public sealed class InpaintMaskIsolationContractTests {
		static string Read(params string[] parts) {
			return File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));
		}

		static Color32 Init = new Color32(10, 20, 30, 255);
		static Color32 Gen = new Color32(200, 210, 220, 255);

		[Test]
		public void ClassicRedo_Default_KeepsGeneratedInsideBrush_AndInitOutside() {
			Assert.IsFalse(InpaintMaskIsolation.PreserveInitOnClassicRedo(255, false, false));
			Assert.IsTrue(InpaintMaskIsolation.PreserveInitOnClassicRedo(0, false, false));
			// Any nonzero brush channel counts as masked (same as the old r>0 test).
			Assert.IsFalse(InpaintMaskIsolation.PreserveInitOnClassicRedo(1, false, false));
		}

		[Test]
		public void ClassicRedo_Flip_KeepsInitInsideBrush() {
			Assert.IsTrue(InpaintMaskIsolation.PreserveInitOnClassicRedo(255, false, true));
			Assert.IsFalse(InpaintMaskIsolation.PreserveInitOnClassicRedo(0, false, true));
		}

		[Test]
		public void ClassicRedo_WebUiInvert_ProtectsInsideBrush_UntilFlip() {
			// SD was asked to change unmasked pixels, so init stays inside the brush.
			Assert.IsTrue(InpaintMaskIsolation.PreserveInitOnClassicRedo(255, true, false));
			Assert.IsFalse(InpaintMaskIsolation.PreserveInitOnClassicRedo(0, true, false));
			// Flip XORs that. Both inversions cancel back to "keep generated inside brush".
			Assert.IsFalse(InpaintMaskIsolation.PreserveInitOnClassicRedo(255, true, true));
			Assert.IsTrue(InpaintMaskIsolation.PreserveInitOnClassicRedo(0, true, true));
		}

		[Test]
		public void ProjectionComplement_FollowsInvertXorFlip_OnlyWhenFlipRewritesTheImage() {
			Assert.IsFalse(InpaintMaskIsolation.ProjectionMaskShouldComplement(false, false, true));
			Assert.IsTrue(InpaintMaskIsolation.ProjectionMaskShouldComplement(true, false, true));
			Assert.IsTrue(InpaintMaskIsolation.ProjectionMaskShouldComplement(false, true, true));
			Assert.IsFalse(InpaintMaskIsolation.ProjectionMaskShouldComplement(true, true, true));
			// Classic strict off: flip does not rewrite the WebUI image, so it must not move the bake.
			Assert.IsFalse(InpaintMaskIsolation.ProjectionMaskShouldComplement(false, true, false));
			Assert.IsTrue(InpaintMaskIsolation.ProjectionMaskShouldComplement(true, true, false));
		}

		[Test]
		public void WebUiInvertFlag_StaysOffForBackgrounds_AndFollowsSettingOnViewport() {
			Assert.AreEqual(0, InpaintMaskIsolation.WebUiInvertFlag(isMakingBackgrounds: true, inpaintOutsideBrush: true));
			Assert.AreEqual(0, InpaintMaskIsolation.WebUiInvertFlag(isMakingBackgrounds: true, inpaintOutsideBrush: false));
			Assert.AreEqual(0, InpaintMaskIsolation.WebUiInvertFlag(isMakingBackgrounds: false, inpaintOutsideBrush: false));
			Assert.AreEqual(1, InpaintMaskIsolation.WebUiInvertFlag(isMakingBackgrounds: false, inpaintOutsideBrush: true));
		}

		[Test]
		public void ComplementMask_IsTheKleinBakeOfWebUiInvert() {
			Assert.AreEqual(0, InpaintMaskIsolation.ComplementMask(255));
			Assert.AreEqual(255, InpaintMaskIsolation.ComplementMask(0));
			Assert.AreEqual(1, InpaintMaskIsolation.ComplementMask(254));
		}

		[Test]
		public void KleinHard_MatchesClassicProtectedRegion_IncludingFlipAndInvertBake() {
			// Invert is baked into the WE channel before this weight runs, so maskR here is already the edit region.
			// Hard stroke, strength 1: weight 1 inside edit, 0 outside.
			Assert.AreEqual(1f, InpaintMaskIsolation.KleinEditWeight(255, flip: false, soft: false, strictIsolation: false, strength: 1f));
			Assert.AreEqual(0f, InpaintMaskIsolation.KleinEditWeight(0, flip: false, soft: false, strictIsolation: false, strength: 1f));
			Assert.AreEqual(0f, InpaintMaskIsolation.KleinEditWeight(255, flip: true, soft: false, strictIsolation: false, strength: 1f));
			Assert.AreEqual(1f, InpaintMaskIsolation.KleinEditWeight(0, flip: true, soft: false, strictIsolation: false, strength: 1f));
			// Strict isolation does not change an already-hard mask.
			Assert.AreEqual(
				InpaintMaskIsolation.KleinEditWeight(1, false, false, false, 1f),
				InpaintMaskIsolation.KleinEditWeight(1, false, false, true, 1f));
		}

		[Test]
		public void KleinSoft_StrictIsolation_KillsNearZeroLeakage_AndKeepsInteriorFeather() {
			const byte leak = 5;      // 5/255 ≈ 0.0196, at or under 0.02 → killed
			const byte feather = 128; // 128/255 ≈ 0.502, interior feather kept
			Assert.AreEqual(0f, InpaintMaskIsolation.KleinEditWeight(leak, false, soft: true, strictIsolation: true, strength: 1f));
			float kept = InpaintMaskIsolation.KleinEditWeight(feather, false, soft: true, strictIsolation: true, strength: 1f);
			Assert.Greater(kept, 0.4f);
			Assert.Less(kept, 0.6f);
			// Strict off keeps the leak so soft inpaint can feather through.
			Assert.Greater(InpaintMaskIsolation.KleinEditWeight(leak, false, soft: true, strictIsolation: false, strength: 1f), 0f);
		}

		[Test]
		public void KleinRedoStrength_BlendsEditRegion_AndLeavesProtectedPixelsOnInit() {
			float w = InpaintMaskIsolation.KleinEditWeight(255, false, false, false, strength: 0.5f);
			Assert.AreEqual(0.5f, w, 0.0001f);
			Color32 blended = InpaintMaskIsolation.BlendTowardGenerated(Init, Gen, w);
			Assert.AreEqual((byte)Mathf.RoundToInt(Mathf.Lerp(Init.r, Gen.r, 0.5f)), blended.r);
			Assert.AreEqual(Init, InpaintMaskIsolation.BlendTowardGenerated(Init, Gen, 0f));
			Assert.AreEqual(Gen, InpaintMaskIsolation.BlendTowardGenerated(Init, Gen, 1f));
		}

		[Test]
		public void ClassicRedo_AllEightSettings_ColorAndNoColor_ShareTheSameClamp() {
			byte[] alphas = { 0, 10, 255 };
			bool[] bits = { false, true };
			foreach (bool noColor in bits)
			foreach (bool strict in bits)
			foreach (bool flip in bits)
			foreach (bool outside in bits)
			foreach (byte alpha in alphas) {
				Color32 got = InpaintMaskIsolation.ApplyClassicRedoPixel(
					Init, Gen, alpha, noColor, strict, flip, outside);
				Color32 expect = ExpectedClassic(alpha, strict, flip, outside);
				string where = $"noColor={noColor} strict={strict} flip={flip} outside={outside} alpha={alpha}";
				Assert.AreEqual(expect, got, where);
			}
		}

		[Test]
		public void ClassicRedo_Feather_IsBrushedForBothColorAndNoColor() {
			// Color binarizes alpha 10 to 255. No Color keeps 10. Both are R>0, so the clamp matches.
			foreach (bool strict in new[] { false, true })
			foreach (bool flip in new[] { false, true })
			foreach (bool outside in new[] { false, true }) {
				Color32 color = InpaintMaskIsolation.ApplyClassicRedoPixel(Init, Gen, 10, false, strict, flip, outside);
				Color32 noColor = InpaintMaskIsolation.ApplyClassicRedoPixel(Init, Gen, 10, true, strict, flip, outside);
				Assert.AreEqual(color, noColor, $"strict={strict} flip={flip} outside={outside}");
			}
		}

		[Test]
		public void KleinRedo_AllEightSettings_ColorAndNoColor_HardStrokeMatchesClassicClamp() {
			bool[] bits = { false, true };
			byte[] alphas = { 0, 10, 255 };
			foreach (bool noColor in bits)
			foreach (bool strict in bits)
			foreach (bool flip in bits)
			foreach (bool outside in bits)
			foreach (byte alpha in alphas) {
				Color32 got = InpaintMaskIsolation.ApplyKleinRedoPixel(
					Init, Gen, alpha, noColor, strict, flip, outside, soft: false, strength: 1f);
				// Hard Klein redo is a full replace on the edit region. Strict off still composites,
				// which lines up with classic strict-on (OG classic would have left SD's image).
				Color32 expect = ExpectedClassic(alpha, strictIsolation: true, flip, outside);
				string where = $"noColor={noColor} strict={strict} flip={flip} outside={outside} alpha={alpha}";
				Assert.AreEqual(expect, got, where);
			}
		}

		[Test]
		public void KleinRedo_SoftNoColor_KeepsFeather_ColorBinarizesIt() {
			const byte feather = 10; // 10/255 ≈ 0.039, above the 0.02 strict cutoff
			Color32 color = InpaintMaskIsolation.ApplyKleinRedoPixel(
				Init, Gen, feather, noColor: false, strictIsolation: true, flipInvertIsolationMask: false,
				inpaintOutsideBrush: false, soft: true, strength: 1f);
			Color32 noColor = InpaintMaskIsolation.ApplyKleinRedoPixel(
				Init, Gen, feather, noColor: true, strictIsolation: true, flipInvertIsolationMask: false,
				inpaintOutsideBrush: false, soft: true, strength: 1f);
			Assert.AreEqual(Gen, color, "Color screen mask is binary, so a soft redo fully takes the brush pixel");
			Assert.AreNotEqual(Gen, noColor);
			Assert.AreNotEqual(Init, noColor);
			Assert.AreEqual((byte)Mathf.RoundToInt(Mathf.Lerp(Init.r, Gen.r, 10f / 255f)), noColor.r);

			// Under the cutoff, strict isolation drops No Color leakage back to init. Color is still a full brush hit.
			const byte leak = 4; // 4/255 ≈ 0.0157
			Color32 colorLeak = InpaintMaskIsolation.ApplyKleinRedoPixel(
				Init, Gen, leak, false, true, false, false, soft: true, strength: 1f);
			Color32 noColorLeak = InpaintMaskIsolation.ApplyKleinRedoPixel(
				Init, Gen, leak, true, true, false, false, soft: true, strength: 1f);
			Assert.AreEqual(Gen, colorLeak);
			Assert.AreEqual(Init, noColorLeak);
		}

		[Test]
		public void KleinRedo_Strength_BlendsBrush_AndKeepsOutsideOnInit_ForColorAndNoColor() {
			foreach (bool noColor in new[] { false, true }) {
				Color32 brush = InpaintMaskIsolation.ApplyKleinRedoPixel(
					Init, Gen, 255, noColor, strictIsolation: true, flipInvertIsolationMask: false,
					inpaintOutsideBrush: false, soft: false, strength: 0.5f);
				Color32 outside = InpaintMaskIsolation.ApplyKleinRedoPixel(
					Init, Gen, 0, noColor, true, false, false, soft: false, strength: 0.5f);
				Assert.AreEqual((byte)Mathf.RoundToInt(Mathf.Lerp(Init.r, Gen.r, 0.5f)), brush.r, "noColor=" + noColor);
				Assert.AreEqual(Init, outside, "noColor=" + noColor);
			}
		}

		static Color32 ExpectedClassic(byte paintAlpha, bool strictIsolation, bool flip, bool outside) {
			if (!strictIsolation) return Gen;
			bool masked = paintAlpha > 0;
			bool preserve = outside ? masked : !masked;
			if (flip) preserve = !preserve;
			return preserve ? Init : Gen;
		}

		[Test]
		public void Wiring_ColorAndNoColor_BothUseOriginalRedoFill_AndNoColorKeepsSmoothMask() {
			string ribbon = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_UI.cs");
			int fill = ribbon.IndexOf("public InpaintingFill Get_InpaintFill()", StringComparison.Ordinal);
			Assert.That(fill, Is.GreaterThanOrEqualTo(0));
			int next = ribbon.IndexOf("public WorkflowRibbon_CurrMode currentMode()", fill, StringComparison.Ordinal);
			string body = ribbon.Substring(fill, next - fill);
			Assert.That(body, Does.Contain("Inpaint_Color"));
			Assert.That(body, Does.Contain("Inpaint_NoColor"));
			int color = body.IndexOf("Inpaint_Color", StringComparison.Ordinal);
			int noColor = body.IndexOf("Inpaint_NoColor", StringComparison.Ordinal);
			Assert.That(body.Substring(color, noColor - color), Does.Contain("InpaintingFill.Original"));
			Assert.That(body.Substring(noColor, body.IndexOf("TotalObject", noColor, StringComparison.Ordinal) - noColor), Does.Contain("InpaintingFill.Original"));

			string shader = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Shaders", "Inpaint_UV_Mask_to_screenMask.shader");
			Assert.That(shader, Does.Contain("float mask = lerp(strict, smooth, _isColorlessMask);"));
			string masker = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_Original.cs");
			Assert.That(masker, Does.Contain("currentMode() == WorkflowRibbon_CurrMode.Inpaint_NoColor"));
			Assert.That(masker, Does.Contain("mat.SetFloat(\"_isColorlessMask\", isColorless? 1:0);"));
		}

		[Test]
		public void Wiring_ClassicClamp_IsStrictAndOriginalFillOnly_KleinCompositeIsSeparate() {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
			int constrain = src.IndexOf("void TryConstrainImg2ImgResult_toScreenMask", StringComparison.Ordinal);
			int klein = src.IndexOf("void TryApplyKleinTxt2imgInpaintComposite", StringComparison.Ordinal);
			Assert.That(constrain, Is.GreaterThanOrEqualTo(0));
			Assert.That(klein, Is.GreaterThan(constrain));
			string constrainBody = src.Substring(constrain, klein - constrain);
			Assert.That(constrainBody, Does.Contain("strictIsolationAtRequest"));
			Assert.That(constrainBody, Does.Contain("InpaintingFill.Original"));
			Assert.That(constrainBody, Does.Contain("PreserveInitOnClassicRedo"));
			Assert.That(constrainBody, Does.Contain("inpainting_mask_invert"));
			int kleinEnd = src.IndexOf("void Assign_TextureArray_Direct", klein, StringComparison.Ordinal);
			if (kleinEnd < 0) kleinEnd = src.Length;
			string kleinBody = src.Substring(klein, kleinEnd - klein);
			Assert.That(kleinBody, Does.Contain("img2img_req != null) return"));
			Assert.That(kleinBody, Does.Contain("KleinEditWeight"));
			Assert.That(kleinBody, Does.Contain("strictIsolationAtRequest"));
			Assert.That(kleinBody, Does.Contain("screenSpaceMask_NE_disposableTex"));
			Assert.That(kleinBody, Does.Contain("BinarizeBrushChannel"));
		}

		[Test]
		public void Wiring_SettingsRows_LoadSaveRestore_AndPayloadUsesSharedFlag() {
			string mgr = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
			Assert.That(mgr, Does.Contain("SD_StrictMaskIsolation"));
			Assert.That(mgr, Does.Contain("SD_InpaintingMaskInvert"));
			Assert.That(mgr, Does.Contain("set_sd_strictMaskIsolation(false)"));
			Assert.That(mgr, Does.Contain("SetFlipInvertIsolationMask(false)"));
			Assert.That(mgr, Does.Contain("set_sd_inpaintingMaskInvert(false)"));
			Assert.That(mgr, Does.Contain("Settings:set_sd_strictMaskIsolation"));
			Assert.That(mgr, Does.Contain("Settings:set_sd_strictIsolationFlipMask"));
			Assert.That(mgr, Does.Contain("Settings:set_sd_inpaintingMaskInvert"));

			string ui = Read("Assets", "_gm", "Features", "Settings", "Settings_UI.cs");
			Assert.That(ui, Does.Contain("Strict inpaint mask isolation (redo affects only masked pixels; off = OG behavior):"));
			Assert.That(ui, Does.Contain("Invert strict isolation mask (keep init inside brush; post-SD only):"));
			Assert.That(ui, Does.Contain("Inpaint outside brush mask (SD changes unmasked only; WebUI invert):"));

			string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
			Assert.That(payload, Does.Contain("StampIsolationDecisionFromSettings"));
			Assert.That(payload, Does.Contain("InpaintMaskIsolation.WebUiInvertFlag"));
			Assert.That(payload, Does.Contain("InpaintMaskIsolation.ComplementMask"));
			Assert.That(payload, Does.Not.Contain("BinarizeScreenMaskRgbInPlace"),
				"Anti-edge WE must stay smooth for projection; hard redo binarizes NE in the composite");
			string socket = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
			Assert.That(socket, Does.Contain("spz.cmd.set_sd_strict_mask_isolation"));
			Assert.That(socket, Does.Contain("SetSdStrictMaskIsolation"));
			// Flip must not be written into the WebUI request. It is post-SD only.
			int payloadMethod = payload.IndexOf("public void Create_img2img_payload", StringComparison.Ordinal);
			int kleinCapture = payload.IndexOf("void CaptureKleinTxt2imgInpaintBakeMask", payloadMethod, StringComparison.Ordinal);
			string img2img = payload.Substring(payloadMethod, kleinCapture - payloadMethod);
			int flag = img2img.IndexOf("WebUiInvertFlag", StringComparison.Ordinal);
			int flagEnd = img2img.IndexOf(";", flag, StringComparison.Ordinal);
			Assert.That(img2img.Substring(flag, flagEnd - flag), Does.Not.Contain("Flip"),
				"Flip stays off the WebUI inpainting_mask_invert request");
			Assert.That(img2img, Does.Contain("ProjectionMaskShouldComplement"));
			Assert.That(img2img, Does.Contain("InvertScreenMaskRgbInPlace(screenMask_withAntiEdge)"));
			Assert.That(img2img, Does.Not.Contain("InvertScreenMaskRgbInPlace(screenMask_skipAntiEdge)"));
			Assert.That(payload, Does.Contain("ProjectionMaskShouldComplement"));
			string cn = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
			Assert.That(cn, Does.Contain("ProjectionMaskShouldComplement"));
			Assert.That(cn, Does.Contain("SD_Generate_PayloadMaker.InvertScreenMaskRgbInPlace(withAntiEdge_)"));
		}
	}
}
