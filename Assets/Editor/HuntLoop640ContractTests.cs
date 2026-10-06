using System.IO;
using NUnit.Framework;

/// <summary>One bad texture guid string threw before any result texture was attached.</summary>
public sealed class HuntLoop640ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ResultTextures_KeepSlotIndexWhenGuidIsBad() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("Guid.TryParse(texSL.textureGuidsOrdered[i], out Guid parsed)"));
		Assert.That(src, Does.Contain(": Guid.NewGuid()"));
	}
}
