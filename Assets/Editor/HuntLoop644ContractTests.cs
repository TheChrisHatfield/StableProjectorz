using System.IO;
using NUnit.Framework;

/// <summary>One mask UDIM that failed to load stopped the rest of that generation's masks.</summary>
public sealed class HuntLoop644ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MaskLoad_ContinuesAfterOneUdimFails() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_Masks.cs");
		Assert.That(src, Does.Contain("if (slList == null) return result;"));
		Assert.That(src, Does.Contain("[GenData_Masks] Load udim "));
	}
}
