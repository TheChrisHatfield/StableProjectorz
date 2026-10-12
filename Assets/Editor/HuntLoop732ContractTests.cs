using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing rmvButton so the rest of setup still runs.</summary>
public sealed class HuntLoop732ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt732_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "UI", "SD_subMesh_IconUI.cs");
		Assert.That(src, Does.Contain(@"if (_rmvButton != null)"));
		Assert.That(src, Does.Contain(@"_rmvButton.onClick.AddListener(OnRemoveButton);"));
	}
}
