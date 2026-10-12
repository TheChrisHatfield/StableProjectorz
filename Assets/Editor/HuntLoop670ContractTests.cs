using System.IO;
using NUnit.Framework;

/// <summary>The upscaler panel threw on Start when the dropdown or a scale button was unbound.</summary>
public sealed class HuntLoop670ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UpscalerPanel_SkipsMissingDropdownAndButtons() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers_MainPanel_UI.cs");
		Assert.That(src, Does.Contain("if (_upscalersDropdown != null)"));
		Assert.That(src, Does.Contain("if (_upscaleVisible_x2_button != null)"));
		Assert.That(src, Does.Contain("if (_upscaleVisible_x4_button != null)"));
	}
}
