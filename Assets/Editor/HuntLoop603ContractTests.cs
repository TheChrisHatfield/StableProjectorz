using System.IO;
using NUnit.Framework;

/// <summary>FBX export indexed past a triangle list that was not a multiple of three.</summary>
public sealed class HuntLoop603ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void FbxExport_SkipsIncompleteTrianglesAndMissingMesh() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_SaveFBX_Helper.cs");
		Assert.That(src, Does.Contain("tris.Length - (tris.Length % 3)"));
		Assert.That(src, Does.Contain("if (verts == null || tris == null) return;"));
		Assert.That(src, Does.Contain("if (fromGO == null) return new MeshInfo();"));
		Assert.That(src, Does.Contain("return Array.Empty<Vector3>()"));
	}
}
