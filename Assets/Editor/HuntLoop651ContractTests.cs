using System.IO;
using NUnit.Framework;

/// <summary>A null ControlNet catalog name became a blank dropdown option and could wipe the previous pick.</summary>
public sealed class HuntLoop651ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetDropdown_SkipsEmptyCatalogName() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(choices[i])) continue;"));
		Assert.That(src, Does.Contain("listUi != null && listUi._preprocessors_list != null"));
		Assert.That(src, Does.Not.Contain("choices.Select(c=>new TMP_Dropdown.OptionData(c ?? \"\"))"));
	}
}
