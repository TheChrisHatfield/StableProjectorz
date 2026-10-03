using System.IO;
using NUnit.Framework;

public sealed class HuntLoop145ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void LeftColumn3d_WaitsForDimensionModeMgr() {
		string src = Read("Assets", "_gm", "Layouts", "LeftPanel", "Left_Column_3D_Placement_UI.cs");
		Assert.That(src, Does.Contain("if (DimensionMode_MGR.instance == null) return;"));
	}
}
