using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {

	/// <summary>
	/// Witness for the original inpaint shape (upstream StableProjectorz img2img):
	/// content camera photographs the painted color, the screen mask is that same UV buffer's alpha,
	/// Color and No Color use Original fill, denoising is the redo slider, and strict isolation off
	/// leaves the model image alone. The ComfyUI StableProjectorz bridge describes the same contract:
	/// the app sends the inpaint image and the inpaint mask, then uses the image that comes back.
	/// </summary>
	public sealed class InpaintOgWitnessTests {
		static string Read(params string[] parts) {
			return File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));
		}

		static readonly Color32 Init = new Color32(10, 20, 30, 255);
		static readonly Color32 Gen = new Color32(200, 210, 220, 255);

		[Test]
		public void StrictOff_ReturnsTheModelPixel_InsideAndOutsideTheBrush() {
			Assert.AreEqual(Gen, InpaintMaskIsolation.ApplyClassicRedoPixel(
				Init, Gen, 255, noColor: false, strictIsolation: false,
				flipInvertIsolationMask: false, inpaintOutsideBrush: false));
			Assert.AreEqual(Gen, InpaintMaskIsolation.ApplyClassicRedoPixel(
				Init, Gen, 0, noColor: false, strictIsolation: false,
				flipInvertIsolationMask: true, inpaintOutsideBrush: true));
			Assert.AreEqual(Gen, InpaintMaskIsolation.ApplyClassicRedoPixel(
				Init, Gen, 40, noColor: true, strictIsolation: false,
				flipInvertIsolationMask: false, inpaintOutsideBrush: false));
		}

		[Test]
		public void StrictOn_KeepsInitOutsideTheBrush_AndTheModelInside() {
			Assert.AreEqual(Gen, InpaintMaskIsolation.ApplyClassicRedoPixel(
				Init, Gen, 255, noColor: false, strictIsolation: true,
				flipInvertIsolationMask: false, inpaintOutsideBrush: false));
			Assert.AreEqual(Init, InpaintMaskIsolation.ApplyClassicRedoPixel(
				Init, Gen, 0, noColor: false, strictIsolation: true,
				flipInvertIsolationMask: false, inpaintOutsideBrush: false));
		}

		[Test]
		public void ColorMaskIsBinary_NoColorKeepsPaintAlpha() {
			Assert.AreEqual(255, InpaintMaskIsolation.ScreenMaskFromPaintAlpha(1, noColor: false));
			Assert.AreEqual(0, InpaintMaskIsolation.ScreenMaskFromPaintAlpha(0, noColor: false));
			Assert.AreEqual(40, InpaintMaskIsolation.ScreenMaskFromPaintAlpha(40, noColor: true));
		}

		[Test]
		public void Payload_PhotographsColorBeforeTheMask_AndSendsTheRedoSlider() {
			string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
			int capture = payload.IndexOf("GetDisposable_ContentCamTexture()", StringComparison.Ordinal);
			Assert.That(capture, Is.GreaterThanOrEqualTo(0));
			int mask = payload.IndexOf("painter.GetDisposable_ScreenMask", capture, StringComparison.Ordinal);
			Assert.That(mask, Is.GreaterThan(capture), "OG captures the content camera, then builds the screen mask.");

			int fill = payload.IndexOf("inpaint_fill_ = WorkflowRibbon_UI.instance.Get_InpaintFill()", StringComparison.Ordinal);
			Assert.That(fill, Is.GreaterThanOrEqualTo(0));
			string denoise = payload.Substring(fill, 500);
			Assert.That(denoise, Does.Contain("denoiseStrength_ = redo"));
			Assert.That(denoise, Does.Not.Contain("Mathf.Max(redo, 0.01f)"));
		}

		[Test]
		public void ColorLayerIsBlittedOnce_InsideTheCapture_NotAgainBeforeTheFrameWait() {
			string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
			string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
			Assert.That(helper, Does.Not.Contain("EnsureInpaintColorLayerAppliedForCapture"));
			int blit = payload.IndexOf("EnsureInpaintColorLayerAppliedForCapture()", StringComparison.Ordinal);
			int cam = payload.IndexOf("GetDisposable_ContentCamTexture()", blit, StringComparison.Ordinal);
			Assert.That(blit, Is.GreaterThanOrEqualTo(0));
			Assert.That(cam, Is.GreaterThan(blit));
		}

		[Test]
		public void ScreenMask_UsesThePaintBuffer_ThenPutsTheColorMaterialBack() {
			string painter = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
			int screen = painter.IndexOf("void GetDisposable_ScreenMask", StringComparison.Ordinal);
			Assert.That(screen, Is.GreaterThanOrEqualTo(0));
			string body = painter.Substring(screen, 700);
			Assert.That(body, Does.Contain("GetLayerCompositeOrFallback()"));
			int fallback = painter.IndexOf("public RenderUdims GetLayerCompositeOrFallback()", StringComparison.Ordinal);
			string fallbackBody = painter.Substring(fallback, 4000);
			Assert.That(fallbackBody, Does.Contain("_ObjectUV_brushedColorRGBA"));

			string masker = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker.cs");
			int render = masker.IndexOf("_masker_original.RenderScreenMask", StringComparison.Ordinal);
			int restore = masker.IndexOf("ShowFinalMat_on_ALL", StringComparison.Ordinal);
			Assert.That(render, Is.GreaterThanOrEqualTo(0));
			Assert.That(restore, Is.GreaterThan(render));
		}

		[Test]
		public void ClassicClampStopsWhenStrictIsOff_KleinCompositeStillAppliesTheMask() {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
			int constrain = src.IndexOf("void TryConstrainImg2ImgResult_toScreenMask", StringComparison.Ordinal);
			int klein = src.IndexOf("void TryApplyKleinTxt2imgInpaintComposite", StringComparison.Ordinal);
			Assert.That(constrain, Is.GreaterThanOrEqualTo(0));
			Assert.That(klein, Is.GreaterThan(constrain));
			string classic = src.Substring(constrain, klein - constrain);
			Assert.That(classic, Does.Contain("if (!strictIsolation) return"));
			int weight = src.IndexOf("KleinEditWeight", klein, StringComparison.Ordinal);
			string kleinBody = src.Substring(klein, weight - klein);
			// Neo never receives a mask. Skipping this blend when the toggle is off would drop the brush.
			Assert.That(kleinBody, Does.Not.Contain("if (!strictIsolation) return"));
		}
	}
}
