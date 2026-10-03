using System.IO;
using NUnit.Framework;

/// <summary>
/// Changing the ControlNet model indexed the dropdown and toggled inpaint image-send without bounds or null checks.
/// </summary>
public sealed class HuntLoop131ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ModelDropdownChange_RejectsStaleIndexAndMissingInpaintChrome() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("ix >= _model_dropdown.options.Count"));
		Assert.That(src, Does.Contain("_contextMenu_gameObj == null || _imgToSend_none_toggle == null"));
		Assert.That(src, Does.Not.Contain("Viewport_StatusText.instance.ShowStatusText"));
	}
}
