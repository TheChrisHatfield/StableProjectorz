using System.IO;
using NUnit.Framework;

/// <summary>
/// Universal CN routing catalogs Forge Neo detection keys (not HF product lists).
/// Full Wan/Lumina weight downloads are not required — same method as InstantX.
/// </summary>
public sealed class ForgeNeoArchCatalogContractTests {

	static string DetectionPy() {
		string[] roots = {
			@"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo\modules_forge\packages\huggingface_guess\detection.py",
			Path.Combine(Directory.GetCurrentDirectory(), "sd-webui-forge-neo",
				"modules_forge", "packages", "huggingface_guess", "detection.py"),
		};
		foreach (string p in roots) {
			if (File.Exists(p)) return File.ReadAllText(p);
		}
		Assert.Ignore("Forge Neo detection.py not on this machine");
		return "";
	}

	[Test]
	public void DetectionPy_DocumentsListedNeoFamilies() {
		string src = DetectionPy();
		if (string.IsNullOrEmpty(src)) return;
		Assert.That(src, Does.Contain("Lumina 2"));
		Assert.That(src, Does.Contain("Wan 2.1"));
		Assert.That(src, Does.Contain("SVDQ Flux"));
		Assert.That(src, Does.Contain("Chroma"));
		Assert.That(src, Does.Contain("Anima"));
		Assert.That(src, Does.Contain("Qwen Image"));
		Assert.That(src, Does.Contain("Krea 2"));
		Assert.That(src, Does.Contain("Ernie Image"));
		Assert.That(src, Does.Contain("PiD"));
		Assert.That(src, Does.Contain("cap_embedder.1.weight"));
		Assert.That(src, Does.Contain("txtfusion.projector.weight"));
		Assert.That(src, Does.Contain("head.modulation"));
	}

	[Test]
	public void AnimaControlNet_IsLlLiteDitInForge() {
		string lite = Path.Combine(@"E:\DRIVE_DOWNLOADS\FORGE_NEO_TRUE_REPO\neo",
			"extensions-builtin", "sd_forge_controlllite", "scripts", "forge_controllllite.py");
		if (!File.Exists(lite))
			lite = Path.Combine(Directory.GetCurrentDirectory(), "sd-webui-forge-neo",
				"extensions-builtin", "sd_forge_controlllite", "scripts", "forge_controllllite.py");
		if (!File.Exists(lite)) Assert.Ignore("Forge LLLite patcher not on this machine");
		string src = File.ReadAllText(lite);
		Assert.That(src, Does.Contain("lllite_dit"));
		Assert.That(src, Does.Contain("ControlLLLiteAnimaPatcher"));
	}
}
