using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing deleteAllNonSelected button so the rest of setup still runs.</summary>
public sealed class HuntLoop730ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt730_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(src, Does.Contain(@"if (_deleteAllNonSelected_button != null)"));
		Assert.That(src, Does.Contain(@"_deleteAllNonSelected_button.onClick.AddListener( OnDeleteAllNonSelected_button );"));
	}
}
