using System.IO;
using NUnit.Framework;

public sealed class MeshUniqueIdImportContractTests {

	[Test]
	public void Import_AssignsMeshIdsBeforeTheLookupMap() {
		string mesh = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "SD_3D_Mesh.cs"));
		Assert.That(mesh, Does.Contain("public void EnsureUniqueId()"));
		Assert.That(mesh, Does.Contain("_uniqueIdAssigned = true;"));

		string container = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "Objs3D_Container.cs"));
		Assert.That(container, Does.Contain("sdMesh.EnsureUniqueId();"));
		Assert.That(container, Does.Contain("while (meshID_to_mesh.ContainsKey(sdMesh.unique_id)"));
		Assert.That(container, Does.Contain("if (unique_ids == null || meshID_to_mesh == null) return found;"));
	}
}
