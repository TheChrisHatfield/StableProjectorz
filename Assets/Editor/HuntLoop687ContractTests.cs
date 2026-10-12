using System.IO;
using NUnit.Framework;

/// <summary>Skip toggling a 3D-icon context menu that was never assigned so the caller does not throw.</summary>
public sealed class HuntLoop687ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt687_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"if (_contextMenu_go == null) return;"));
	}
}
