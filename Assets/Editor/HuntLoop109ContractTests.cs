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
		int sample = src.IndexOf("public static ushort SampleMeshIdAtViewport01_static");
		int sampleEnd = src.IndexOf("bool AreTexturesFlipped_Y", sample);
		Assert.That(sample, Is.GreaterThan(0));
		Assert.That(sampleEnd, Is.GreaterThan(sample));
		string sampleBody = src.Substring(sample, sampleEnd - sample);
		Assert.That(sampleBody, Does.Contain("finally"));
		Assert.That(sampleBody, Does.Contain("RenderTexture.active = originalActive"));
		string hover = src.Substring(0, dominant);
		Assert.That(hover, Does.Contain("RenderTexture.active = prevC"));
	}
}
