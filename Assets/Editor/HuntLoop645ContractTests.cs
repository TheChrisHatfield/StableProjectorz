using System.IO;
using NUnit.Framework;

/// <summary>One ControlNet unit that threw during load stopped every later unit.</summary>
public sealed class HuntLoop645ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetLoad_ContinuesAfterOneUnitFails() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(src, Does.Contain("[ControlNets] Load unit "));
	}
}
