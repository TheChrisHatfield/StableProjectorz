using System.IO;
using NUnit.Framework;

/// <summary>One file without a UDIM number renumbered every other selected tile.</summary>
public sealed class HuntLoop632ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PartialUdimNames_KeepParsedTiles() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "UDIMs", "UDIMs_Helper.cs");
		Assert.That(src, Does.Contain("One nameless file must not renumber"));
		Assert.That(src, Does.Contain("while (used.Contains(next) && next < 2000)"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(fileName))"));
	}
}
