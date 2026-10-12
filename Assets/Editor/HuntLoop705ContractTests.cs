using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing exportMeshButton so the rest of setup still runs.</summary>
public sealed class HuntLoop705ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt705_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"if (_exportMeshButton != null)"));
		Assert.That(src, Does.Contain(@"_exportMeshButton.onClick.AddListener(OnExportMeshButton);"));
	}
}
