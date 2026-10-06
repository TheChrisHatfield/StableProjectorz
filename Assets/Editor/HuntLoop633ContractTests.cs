using System.IO;
using NUnit.Framework;

/// <summary>Loading a generation threw when the texture or UDIM list was shorter than the guid list.</summary>
public sealed class HuntLoop633ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Load_StopsAtTheShorterList() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("Mathf.Min(num, texList.Count)"));
		Assert.That(src, Does.Contain("Mathf.Min(num, texSL.udims.Count)"));
		Assert.That(src, Does.Contain("texList.GetRange(0, nTex)"));
	}
}
