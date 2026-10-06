using System.IO;
using NUnit.Framework;

/// <summary>Removing or selecting a mesh assumed every model list was allocated.</summary>
public sealed class HuntLoop596ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ModelSelection_SkipsMissingLists() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		Assert.That(src, Does.Contain("if (o3d == null || o3d.currModelRootGO == null)"));
		Assert.That(src, Does.Contain("o3d.meshes != null ? o3d.meshes.ToList()"));
		Assert.That(src, Does.Contain("if (mesh == null || o3d == null || o3d.selectedMeshes == null) return;"));
	}
}
