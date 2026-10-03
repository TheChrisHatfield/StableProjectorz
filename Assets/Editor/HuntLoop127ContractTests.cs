using System.IO;
using NUnit.Framework;

/// <summary>
/// ControlNet model and preprocessor names indexed dropdown.value after a refresh left it past the list.
/// </summary>
public sealed class HuntLoop127ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetDropdown_RejectsValuePastOptions() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("ix >= dropdown.options.Count"));
		Assert.That(src, Does.Contain("TryDropdownOptionText"));
		Assert.That(src, Does.Not.Contain("options[_preprocessor_dropdown.value]"));
		Assert.That(src, Does.Not.Contain("options[_model_dropdown.value]"));
	}
}
