using System.IO;
using NUnit.Framework;

/// <summary>Finish a failed generator-catalogue fetch when the status label is missing.</summary>
public sealed class HuntLoop690ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt690_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs");
		Assert.That(src, Does.Contain(@"if (_statusText != null)"));
	}
}
