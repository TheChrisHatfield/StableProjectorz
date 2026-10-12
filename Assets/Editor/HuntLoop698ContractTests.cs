using System.IO;
using NUnit.Framework;

/// <summary>Skip locating the multi-image dummy slot when the grid is missing so Start can finish.</summary>
public sealed class HuntLoop698ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt698_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		Assert.That(src, Does.Contain(@"if (_grid == null) return;"));
	}
}
