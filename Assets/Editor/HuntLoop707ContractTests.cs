using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing wholeIcon button so the rest of setup still runs.</summary>
public sealed class HuntLoop707ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt707_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_UI.cs");
		Assert.That(src, Does.Contain(@"if (_wholeIcon_button != null)"));
		Assert.That(src, Does.Contain(@"_wholeIcon_button._onMouseClick += OnMouseClick;"));
	}
}
