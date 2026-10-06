using System.IO;
using NUnit.Framework;

/// <summary>Raw-image aspect wrote through a missing fitter and indexed an empty texture list.</summary>
public sealed class HuntLoop592ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RawImageAspect_SkipsMissingFitterAndEmptyList() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Resizing the UI", "RawImage_with_aspect.cs");
		Assert.That(src, Does.Contain("if (aspectRatioFitter == null) return;"));
		Assert.That(src, Does.Contain("_rawImage.texture.height < 1"));
		Assert.That(src, Does.Contain("_texturesToShow.Count > 0"));
	}
}
