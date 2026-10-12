using System.IO;
using NUnit.Framework;

/// <summary>One missing preprocessor-resolution toggle aborted the rest of the unit.</summary>
public sealed class HuntLoop681ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PreprocessorRes_SkipsMissingToggle() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlnetPreprocessor_UI.cs");
		Assert.That(src, Does.Contain("void BindResToggle(Toggle toggle)"));
		Assert.That(src, Does.Contain("if (toggle == null) return;"));
		Assert.That(src, Does.Contain("if (_preprocessorRes_hoverMe != null)"));
		Assert.That(src, Does.Contain("_preprocessorRes_05 != null && _preprocessorRes_05.isOn"));
		Assert.That(src, Does.Contain("if(!isOn || tog == null)"));
	}
}
