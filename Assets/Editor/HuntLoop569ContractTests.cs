using System.IO;
using NUnit.Framework;

/// <summary>Delight allocated render targets before the source texture existed.</summary>
public sealed class HuntLoop569ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Delight_StopsWhenSourceHasNoSize() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Delight", "Delight_MGR.cs");
		Assert.That(src, Does.Contain("if (genData_from == null) yield break;"));
		Assert.That(src, Does.Contain("if (texRef == null) yield break;"));
		Assert.That(src, Does.Contain("if (wh.x < 1 || wh.y < 1) yield break;"));
	}
}
