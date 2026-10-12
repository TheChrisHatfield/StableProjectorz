using System.IO;
using NUnit.Framework;

/// <summary>Loading a saved ControlNet dropdown threw when the dropdown or an option was null.</summary>
public sealed class HuntLoop667ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetLoadDropdown_SkipsMissingList() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (dropdown == null || dropdown.options == null) return;"));
		Assert.That(src, Does.Contain("opt != null && opt.text== wantedVal"));
	}
}
