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
}
