using System.IO;
using NUnit.Framework;

public sealed class SdWidthHeightRenderTexContractTests {

	[Test]
	public void Resize_SkipsNonPositiveSizeAndNullSubscribeCallback() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "RenderTex_from_SD_WidthHeight.cs"));
		Assert.That(src, Does.Contain("if (wantedSizeInt.x < 1 || wantedSizeInt.y < 1){ return; }"));
		Assert.That(src, Does.Contain("if (res.y < 1f || res.x < 1f){ return res; }"));
		Assert.That(src, Does.Contain("onCreatedRT?.Invoke(_renderTexture)"));
	}
}
