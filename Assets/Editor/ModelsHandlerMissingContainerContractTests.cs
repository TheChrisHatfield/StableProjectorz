using System.IO;
using NUnit.Framework;

public sealed class ModelsHandlerMissingContainerContractTests {

	[Test]
	public void PublicMeshLists_StayEmptyWhenTheContainerIsMissing() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs"));
		Assert.That(src, Does.Contain("o3d != null && o3d.selectedMeshes != null ? o3d.selectedMeshes : EmptyMeshes"));
		Assert.That(src, Does.Contain("o3d != null && o3d.renderers != null ? o3d.renderers : EmptyRenderers"));
		Assert.That(src, Does.Contain("o3d != null ? o3d.GetTotalBounds_ofSelectedMeshes() : new Bounds()"));
		Assert.That(src, Does.Contain("if (o3d == null || o3d.meshID_to_mesh == null){ return null; }"));
		Assert.That(src, Does.Contain("if (list == null || list.Count == 0)"));
	}
}
