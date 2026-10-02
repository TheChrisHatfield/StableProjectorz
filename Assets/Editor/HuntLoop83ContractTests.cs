using System.IO;
using NUnit.Framework;

/// <summary>
/// ControlNet save and load indexed a unit slot that had not been created yet.
/// </summary>
public sealed class HuntLoop83ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetList_SkipsMissingUnits() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(src, Does.Contain("if (_controlNet_units == null || act_unitAndIndex == null) return"));
		Assert.That(src, Does.Contain("if (spz == null) return"));
		Assert.That(src, Does.Contain("if (_controlNet_units[i] == null || unitsSL[i] == null) continue"));
	}
}
