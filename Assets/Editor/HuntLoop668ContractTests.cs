using System.IO;
using NUnit.Framework;

/// <summary>Changing a preprocessor threw when the threshold sliders were unbound.</summary>
public sealed class HuntLoop668ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetPreprocessorChange_SkipsMissingThreshSliders() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (_threshSliders != null)"));
		Assert.That(src, Does.Contain("_threshSliders.OnUnitAltered();"));
	}
}
