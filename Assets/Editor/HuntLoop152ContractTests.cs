using System.IO;
using NUnit.Framework;

public sealed class HuntLoop152ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ApplyStartingColor_ArchiveNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("var archive = GenData2D_Archive.instance"));
		Assert.That(src, Does.Contain("archive != null && archive.Find_GenData_ofKind"));
	}
}
