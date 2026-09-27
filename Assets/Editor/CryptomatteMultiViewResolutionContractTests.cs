using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz;

/// <summary>
/// Spec spz-cryptomatte R6/R12: each camera EXR stays at contrast-depth authoring size
/// (not Flux latent). Union uses the merged depth raster. Packs route by camera index.
/// </summary>
public sealed class CryptomatteMultiViewResolutionContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Capture_DrawsMatteAtContrastRtSize_NotLinearPass() {
		string depth = Read("Assets", "_gm", "Features", "Camera", "Depth", "Depth_UserCamera.cs");
		Assert.That(depth, Does.Contain("ix_specificViewCam(_view_camera_inParent)"));
		int linear = depth.IndexOf("ensureLinearDepth:true", StringComparison.Ordinal);
		int contrast = depth.IndexOf("ensureLinearDepth:false", StringComparison.Ordinal);
		int draw = depth.IndexOf("DrawContrastMatte", StringComparison.Ordinal);
		Assert.That(linear, Is.GreaterThan(0));
		Assert.That(contrast, Is.GreaterThan(linear));
		Assert.That(draw, Is.GreaterThan(contrast));
		Assert.That(depth, Does.Contain("if (!ensureLinearDepth)"));
		string capture = Read("Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs");
		Assert.That(capture, Does.Contain("full-frame matte at contrast-depth size"));
		Assert.That(capture, Does.Contain("return new Vector2(0.5f, 0.5f)"));
		Assert.That(capture, Does.Contain("cryptomatte_cam\" + note.viewCameraIndex"));
		Assert.That(capture, Does.Contain("ManifestKey(meshName, cam)"));
		string mgr = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(mgr, Does.Contain("vcam.depthCam.RenderDepth_of_Objects(r32_linear, r32_contrast, flags, i)"));
	}

	[Test]
	public void Apply_KeepsExrNative_LatentIsSampleSize_UnionIsMergedDepth() {
		string apply = Read("Assets", "_gm", "Features", "StableDiffusion", "Cryptomatte", "CryptomatteComfyApply.cs");
		Assert.That(apply, Does.Contain("AlignLatent(width)"));
		Assert.That(apply, Does.Contain("[\"exr_path\"] = exrs[i]"));
		Assert.That(apply, Does.Contain("GetDisposable_DepthTexture"));
		Assert.That(apply, Does.Contain("union_controlnet_type\"] = \"depth\""));
		Assert.That(apply, Does.Not.Contain("CapturedWidth"));
		Assert.That(apply, Does.Contain("ViewCameraIndexFromExrPath"));
		JObject g = CryptomatteComfyApply.BuildApiPrompt(
			new[] { @"C:\tmp\cryptomatte_cam0.exr", @"C:\tmp\cryptomatte_cam2.exr" },
			"p", "", "ckpt.safetensors", "", 768, 512, 8, 1, 0.85f, 0f, 1f, "spz_union_depth.png");
		Assert.That(g["2"]["inputs"]["exr_path"]?.ToString(), Does.Contain("cryptomatte_cam0"));
		Assert.That(g["101"]["inputs"]["exr_path"]?.ToString(), Does.Contain("cryptomatte_cam2"));
		Assert.That(g["20"]["inputs"]["width"]?.Value<int>(), Is.EqualTo(768));
		Assert.That(g["20"]["inputs"]["height"]?.Value<int>(), Is.EqualTo(512));
		Assert.That(g["30"]?["class_type"]?.ToString(), Is.EqualTo("LoadImage"));
		Assert.That(g.ToString(), Does.Not.Contain("Canny"));
		JObject empty = CryptomatteComfyApply.BuildApiPrompt(
			Array.Empty<string>(), "p", "", "ckpt.safetensors", "", 512, 512, 4, 1, 0.85f, 0f, 1f, "spz_union_depth.png");
		Assert.That(empty.ToString(), Does.Not.Contain("CryptoFluxControlNet"));
		Assert.That(empty["22"]["inputs"]["positive"]?[0]?.ToString(), Is.EqualTo("19"));
	}

	[Test]
	public void CollectExrs_OrdersByCameraIndex_ForCryptoC6Slots() {
		string dir = Path.Combine(Path.GetTempPath(), "spz_crypto_mv_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		string cam2 = Path.Combine(dir, "cryptomatte_cam2.exr");
		string cam0 = Path.Combine(dir, "cryptomatte_cam0.exr");
		string cam5 = Path.Combine(dir, "cryptomatte_cam5.exr");
		File.WriteAllBytes(cam2, new byte[] { 2 });
		File.WriteAllBytes(cam0, new byte[] { 0 });
		File.WriteAllBytes(cam5, new byte[] { 5 });
		try {
			var intermediates = new SD_GenRequestArgs_byproducts();
			intermediates.AddCryptomatteSlot(new CryptomatteSlotRoute { packIndex = 3, exrFiles = new[] { cam5 } });
			intermediates.AddCryptomatteSlot(new CryptomatteSlotRoute { packIndex = 1, exrFiles = new[] { cam2 } });
			intermediates.AddCryptomatteSlot(new CryptomatteSlotRoute { packIndex = 2, exrFiles = new[] { cam0 } });
			List<string> ordered = CryptomatteComfyApply.CollectExrs(intermediates);
			Assert.That(ordered, Is.EqualTo(new[] { cam0, cam2, cam5 }));
			Assert.That(CryptomatteHash.ManifestKey("arm", 0), Is.EqualTo("arm_cam0"));
			Assert.That(CryptomatteHash.ManifestKey("arm", 2), Is.EqualTo("arm_cam2"));
			Assert.That(CryptomatteHash.ManifestKey("arm", 0), Is.Not.EqualTo(CryptomatteHash.ManifestKey("arm", 2)));
		} finally {
			try { Directory.Delete(dir, true); } catch { /* */ }
		}
	}
}
