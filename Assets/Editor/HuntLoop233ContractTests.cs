using System.IO;
using NUnit.Framework;

public sealed class HuntLoop233ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DelightDebugUpdate_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Delight", "Delight_MGR.cs");
		Assert.That(src, Does.Contain("if (archive == null) return;"));
	}
}
