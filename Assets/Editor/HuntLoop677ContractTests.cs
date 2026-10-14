using System.IO;
using NUnit.Framework;

/// <summary>One missing What-to-send toggle aborted the rest of the ControlNet context menu.</summary>
public sealed class HuntLoop677ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetSendMenu_SkipsMissingToggle() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		Assert.That(src, Does.Contain("void BindWhatToSend(Toggle toggle, WhatImageToSend_CTRLNET what)"));
		Assert.That(src, Does.Contain("if (toggle == null) return;"));
		Assert.That(src, Does.Contain("void BindHowResize(Toggle toggle, HowToResizeImg_CTRLNET how)"));
	}

	[Test]
	public void CustomImageCopy_ReleasesTheTemporaryEvenIfReadbackThrows() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		int i = src.IndexOf("public Texture2D GetCustomImg_sysFile_disposableCpy()", System.StringComparison.Ordinal);
		int j = src.IndexOf("public Texture2D GetCryptomattePreview_disposableCpy()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		Assert.That(j, Is.GreaterThan(i));
		string body = src.Substring(i, j - i);
		int blit = body.IndexOf("Graphics.Blit(src, rt)", System.StringComparison.Ordinal);
		int fin = body.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(blit, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(blit));
		Assert.That(body.Substring(fin), Does.Contain("ReleaseTemporary(rt)"));
	}
}
