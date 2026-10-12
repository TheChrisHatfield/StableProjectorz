using System.IO;
using NUnit.Framework;

/// <summary>Keep a spawned catalogue row when the trailing more-to-come label is missing.</summary>
public sealed class HuntLoop692ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt692_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs");
		Assert.That(src, Does.Contain(@"if (_moreToCome_text != null)"));
	}
}
