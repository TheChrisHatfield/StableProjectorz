using System.IO;
using NUnit.Framework;

/// <summary>Stop the 3D-icon generate confirm label from throwing every frame when the label is missing.</summary>
public sealed class HuntLoop688ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt688_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain(@"if (_text == null || Time.time <= _confirmByTime) return;"));
	}
}
