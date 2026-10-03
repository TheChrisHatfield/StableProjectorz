using System.IO;
using NUnit.Framework;

/// <summary>
/// Mesh-id clicks ReadPixels a 1px rect. UV 1 or a zero-size id target starts that read out of bounds.
/// </summary>
public sealed class HuntLoop108ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MeshIdSample_ClampsPixelRead() {
		string src = Read("Assets", "_gm", "Features", "3D Clicking", "ClickSelect_Meshes_MGR.cs");
		Assert.That(src, Does.Contain("if (id_tex == null || id_tex.width < 1 || id_tex.height < 1) { return 0; }"));
		Assert.That(src, Does.Contain("Mathf.Clamp(uv.x * id_tex.width, 0f, id_tex.width - 1f)"));
	}
}
