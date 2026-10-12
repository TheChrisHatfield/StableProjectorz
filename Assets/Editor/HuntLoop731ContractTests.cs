using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing wholeIcon button so the rest of setup still runs.</summary>
public sealed class HuntLoop731ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt731_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "UI", "SD_subMesh_IconUI.cs");
		Assert.That(src, Does.Contain(@"if (_wholeIcon_button != null)"));
		Assert.That(src, Does.Contain(@"_wholeIcon_button.onClick.AddListener(OnWholeIcon_button);"));
	}
}
