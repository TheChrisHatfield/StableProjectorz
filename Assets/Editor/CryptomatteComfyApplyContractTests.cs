using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz;

/// <summary>
/// Spec spz-cryptomatte R11/R12: GEN ART apply is Comfy converter + CryptoFluxControlNet packs
/// + Union on merged depth — not Forge RGB, not clown canny.
/// </summary>
public sealed class CryptomatteComfyApplyContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Helper_RoutesCryptomatteToComfyNotForgeWhenExrPresent() {
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(helper, Does.Contain("CoSendForgeOrComfyCryptomatte"));
		Assert.That(helper, Does.Contain("CryptomatteComfyApply.CoGenerate"));
		Assert.That(helper, Does.Contain("AbortIfCryptomatteExrMissing"));
		Assert.That(helper, Does.Contain("ApplyTxt2imgResponse"));
		Assert.That(helper, Does.Contain("Comfy Cryptomatte + Union (depth)"));
		Assert.That(helper, Does.Contain("!CryptomatteComfyApply.ShouldApply(intermediates)"));
		Assert.That(helper, Does.Contain("bool cryptoApply = CryptomatteComfyApply.ShouldApply(intermediates)"));
		Assert.That(helper, Does.Contain("CoInterruptComfyCryptomatteThenFinish"));
		Assert.That(helper, Does.Contain("CryptomatteComfyApply.CoInterrupt"));
		Assert.That(helper, Does.Contain("!_applyTxt2imgFromCryptomatteComfy && RejectKleinDepthLikeResult"));
		Assert.That(helper, Does.Contain("FailComfyCryptomatte"));
		Assert.That(helper, Does.Contain("OnTerminatedGeneration(_latestGenData)"));
		Assert.That(helper, Does.Contain("try {"));
		Assert.That(helper, Does.Contain("finally {"));
		Assert.That(helper, Does.Contain("_comfyCryptomatteApplyInFlight = false"));
		Assert.That(helper, Does.Contain("_generationCooldownUntil = Time.unscaledTime + _generationCooldown"));
		Assert.That(helper, Does.Contain("Comfy Cryptomatte result apply failed"));
		string apply = Read("Assets", "_gm", "Features", "StableDiffusion", "Cryptomatte", "CryptomatteComfyApply.cs");
		Assert.That(apply, Does.Contain("catch {"));
		Assert.That(apply, Does.Contain("downloadHandler.data.Length == 0"));
		Assert.That(apply, Does.Contain("needs a CryptoFlux ControlNet folder"));
		Assert.That(apply, Does.Contain("CoUploadB64Png"));
		Assert.That(apply, Does.Contain("VAEEncode"));
		Assert.That(apply, Does.Contain("PrefCryptoModel"));
		int ckptFail = apply.IndexOf("Cryptomatte Comfy apply needs a checkpoint filename", StringComparison.Ordinal);
		int upload = apply.IndexOf("CoUploadPng", StringComparison.Ordinal);
		Assert.That(ckptFail, Is.GreaterThan(0));
		Assert.That(upload, Is.GreaterThan(ckptFail));
		string list = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(list, Does.Contain("HasActivatedCryptomatteTap"));
		int nullUnits = list.IndexOf("if (_controlNet_units == null){", StringComparison.Ordinal);
		Assert.That(nullUnits, Is.GreaterThan(0));
		string early = list.Substring(nullUnits, 280);
		Assert.That(early, Does.Contain("AppendCryptomatteSlotRoutes(intermediates)"));
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(hub, Does.Contain("HasActivatedCryptomatteTap"));
		Assert.That(hub, Does.Contain("hasCryptomatteTap"));
		Assert.That(hub, Does.Contain("&& !cryptoTap"));
	}

	[Test]
	public void BuildApiPrompt_ConverterPacksAndUnionDepth_NoCannyClown() {
		var exrs = new List<string> { @"C:\tmp\cam0.exr", @"C:\tmp\cam1.exr" };
		JObject g = CryptomatteComfyApply.BuildApiPrompt(
			exrs, "a cat", "bad", "flux.safetensors", @"models\crypto.safetensors",
			1024, 1024, 20, 42, 0.8f, 0f, 1f, "spz_union_depth.png");
		Assert.That(g["2"]?["class_type"]?.ToString(), Is.EqualTo("CryptomatteConverter"));
		Assert.That(g["101"]?["class_type"]?.ToString(), Is.EqualTo("CryptomatteConverter"));
		Assert.That(g["1"]?["class_type"]?.ToString(), Is.EqualTo("CryptoFluxControlNet"));
		Assert.That(g["1"]["inputs"]["crypto_c6"]?[1]?.Value<int>(), Is.EqualTo(2));
		Assert.That(g["1"]["inputs"]["crypto_c6_2"]?[0]?.ToString(), Is.EqualTo("101"));
		Assert.That(g["19"]?["class_type"]?.ToString(), Is.EqualTo("FluxUnionControlNetApply"));
		Assert.That(g["19"]["inputs"]["union_controlnet_type"]?.ToString(), Is.EqualTo("depth"));
		Assert.That(g["19"]["inputs"]["image"]?[0]?.ToString(), Is.EqualTo("30"));
		Assert.That(g["30"]?["class_type"]?.ToString(), Is.EqualTo("LoadImage"));
		Assert.That(g.ToString(), Does.Not.Contain("Canny"));
		Assert.That(g.ToString(), Does.Not.Contain("\"canny\""));
		Assert.That(g["1"]["inputs"]["preflight_only"]?.Value<bool>(), Is.False);
		Assert.That(g["20"]["inputs"]["width"]?.Value<int>(), Is.EqualTo(1024));
		Assert.That(g["22"]["inputs"]["denoise"]?.Value<float>(), Is.EqualTo(1f).Within(0.001f));
		JObject i2 = CryptomatteComfyApply.BuildApiPrompt(
			exrs, "a cat", "bad", "flux.safetensors", @"models\crypto.safetensors",
			1024, 1024, 20, 42, 0.8f, 0f, 1f, "spz_union_depth.png", 0.45f, "spz_crypto_init.png");
		Assert.That(i2["31"]?["class_type"]?.ToString(), Is.EqualTo("LoadImage"));
		Assert.That(i2["32"]?["class_type"]?.ToString(), Is.EqualTo("VAEEncode"));
		Assert.That(i2["22"]["inputs"]["latent_image"]?[0]?.ToString(), Is.EqualTo("32"));
		Assert.That(i2["22"]["inputs"]["denoise"]?.Value<float>(), Is.EqualTo(0.45f).Within(0.001f));
		Assert.That(i2["20"], Is.Null);
		Assert.That(CryptomatteComfyApply.SanitizeCryptoModelPath("none"), Is.Empty);
		Assert.That(CryptomatteComfyApply.AlignLatent(1000), Is.EqualTo(992));
		Assert.That(CryptomatteComfyApply.AlignLatent(8), Is.EqualTo(64));
		Assert.That(CryptomatteComfyApply.ComfyCheckpointName(@"C:\models\flux1-dev.safetensors"),
			Is.EqualTo("flux1-dev.safetensors"));
		Assert.That(CryptomatteComfyApply.SanitizeCryptoModelPath("none"), Is.EqualTo(""));
		Assert.That(CryptomatteComfyApply.SanitizeCryptoModelPath("control_v11f1p_sd15_depth.pth"), Is.EqualTo(""));
		Assert.That(CryptomatteComfyApply.SanitizeCryptoModelPath("FLUX.1-dev-ControlNet-Union-Pro.safetensors"), Is.EqualTo(""));
		Assert.That(CryptomatteComfyApply.SanitizeCryptoModelPath(@"F:\models\flux-controlnet\crypto-cn\final"),
			Does.Contain("crypto-cn"));
		Assert.That(CryptomatteComfyApply.DescribePromptFailure(JObject.Parse(
			@"{""node_errors"":{""1"":{""errors"":[{""message"":""missing""}]}}}")), Does.Contain("node_errors"));
		Assert.That(CryptomatteComfyApply.DescribePromptFailure(JObject.Parse(@"{""prompt_id"":""abc""}")), Is.Null);
		Assert.That(CryptomatteComfyApply.ComfyUploadedImageWidget(JObject.Parse(
			@"{""name"":""spz_union_depth.png"",""subfolder"":""input""}")),
			Is.EqualTo("input/spz_union_depth.png"));
		Assert.That(CryptomatteComfyApply.ComfyUploadedImageWidget(JObject.Parse(
			@"{""name"":""spz_union_depth.png""}")), Is.EqualTo("spz_union_depth.png"));
		Assert.That(CryptomatteComfyApply.DefaultOrigin, Does.Contain("8188"));
		Assert.That(CryptomatteComfyApply.OriginLooksLikeForgeWebui("http://127.0.0.1:7860"), Is.True);
		Assert.That(CryptomatteComfyApply.OriginLooksLikeForgeWebui("http://127.0.0.1:8188"), Is.False);
	}

	[Test]
	public void ShouldApply_RequiresExrOnDisk() {
		var empty = new SD_GenRequestArgs_byproducts();
		empty.AddCryptomatteSlot(new CryptomatteSlotRoute { exrFiles = new[] { "nope.exr" } });
		Assert.That(CryptomatteComfyApply.HasSlotIntent(empty), Is.True);
		Assert.That(CryptomatteComfyApply.ShouldApply(empty), Is.False);
		Assert.That(CryptomatteComfyApply.MissingExrMessage(empty), Does.Contain("no EXR"));

		string path = Path.Combine(Path.GetTempPath(), "spz_crypto_apply_test.exr");
		File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
		try {
			var ready = new SD_GenRequestArgs_byproducts();
			ready.AddCryptomatteSlot(new CryptomatteSlotRoute { exrFiles = new[] { path } });
			Assert.That(CryptomatteComfyApply.ShouldApply(ready), Is.True);
			Assert.That(CryptomatteComfyApply.CollectExrs(ready), Does.Contain(path));
		} finally {
			if (File.Exists(path)) File.Delete(path);
		}
	}
}
