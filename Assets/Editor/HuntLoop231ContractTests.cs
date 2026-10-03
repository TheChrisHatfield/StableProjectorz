using System.IO;
using NUnit.Framework;

public sealed class HuntLoop231ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectLoad_PaintStackNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("PaintLayerStack_MGR.instance?.Load(spz)"));
	}
}
