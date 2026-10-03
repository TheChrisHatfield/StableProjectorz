using System.IO;
using NUnit.Framework;

/// <summary>
/// Hover mesh-id sampling clamps to width-1. A zero-size id target makes that clamp throw.
/// </summary>
public sealed class HuntLoop109ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HoverMeshId_SkipsZeroSizeTarget() {
		string src = Read("Assets", "_gm", "Features", "3D Clicking", "ClickSelect_Meshes_MGR.cs");
		Assert.That(src, Does.Contain("if (id_tex == null || id_tex.width < 1 || id_tex.height < 1) { return false; }"));
		int dominant = src.IndexOf("SampleDominantMeshIdNearViewport01");
		Assert.That(dominant, Is.GreaterThanOrEqualTo(0));
		Assert.That(src.IndexOf("if (id_tex == null || id_tex.width < 1 || id_tex.height < 1) { return 0; }", dominant), Is.GreaterThan(dominant));
	}
}
