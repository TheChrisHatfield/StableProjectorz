using System.IO;
using NUnit.Framework;

/// <summary>Switching a Reference preprocessor threw when the ControlNet list was missing.</summary>
public sealed class HuntLoop669ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ReferenceAdjust_SkipsMissingControlNetList() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (SD_ControlNetsList_UI.instance == null) return;"));
	}
}
