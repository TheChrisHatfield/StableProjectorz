using System.IO;
using NUnit.Framework;

/// <summary>Keep the second click able to generate a 3D icon when the confirm label is missing.</summary>
public sealed class HuntLoop689ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt689_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"if (_text != null) _text.text = ""ok?"""));
		Assert.That(src, Does.Contain(@"if (_text != null) _text.text = ""GEN"""));
	}
}
