using System.IO;
using NUnit.Framework;

/// <summary>
/// A ControlNet refresh with a missing model list threw inside the fetch loop and stopped it.
/// </summary>
public sealed class HuntLoop124ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetDropdown_AcceptsMissingChoices() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (dropdown == null || dropdown.IsExpanded) return;"));
		Assert.That(src, Does.Contain("if (choices == null) choices = System.Array.Empty<string>();"));
		string list = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(list, Does.Contain("catch (System.Exception ex) { UnityEngine.Debug.LogException(ex); }"));
	}
}
