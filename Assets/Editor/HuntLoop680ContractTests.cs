using System.IO;
using NUnit.Framework;

/// <summary>ControlNet download helper threw every frame when the slide-out or dropdown was missing.</summary>
public sealed class HuntLoop680ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetDownload_SkipsMissingSlideOut() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_DownloadHelper.cs");
		Assert.That(src, Does.Contain("if (_getMore_slideOut == null || _modelsDropdown == null) return;"));
		Assert.That(src, Does.Contain("if (_download_mandatoryDepthModel != null)"));
	}
}
