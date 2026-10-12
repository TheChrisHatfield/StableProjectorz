using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing generateButton so the rest of setup still runs.</summary>
public sealed class HuntLoop706ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt706_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"if (_generateButton != null)"));
		Assert.That(src, Does.Contain(@"_generateButton.onClick.AddListener(OnGenerateButton);"));
	}
}
