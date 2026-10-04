using System.IO;
using NUnit.Framework;

public sealed class HuntLoop468ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop468_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ProjectionsMasking", "Projections_MaskPainter.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EquipMaterial_on_Specific( selectedMeshes, _brushMaterial );"));
	}
}
