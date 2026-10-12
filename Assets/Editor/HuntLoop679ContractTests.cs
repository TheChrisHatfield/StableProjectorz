using System.IO;
using NUnit.Framework;

/// <summary>ControlNet dropdown Awake threw when a dropdown was unbound.</summary>
public sealed class HuntLoop679ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetDropdownAwake_SkipsMissingDropdown() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (_model_dropdown != null)"));
		Assert.That(src, Does.Contain("if (_preprocessor_dropdown != null)"));
	}
}
