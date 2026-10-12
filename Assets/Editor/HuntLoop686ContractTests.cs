using System.IO;
using NUnit.Framework;

/// <summary>Treat a missing 3D-icon context menu as hidden instead of throwing when something asks if it is showing.</summary>
public sealed class HuntLoop686ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt686_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"_contextMenu_go != null && _contextMenu_go.activeSelf"));
	}
}
