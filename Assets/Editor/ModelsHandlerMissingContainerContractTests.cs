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
		int nav = src.IndexOf("public bool TryGetNavigationReferenceWorldPoint(", System.StringComparison.Ordinal);
		int manip = src.IndexOf("public SD_3D_Mesh GetManipulationTargetMesh()", System.StringComparison.Ordinal);
		Assert.That(nav, Is.GreaterThan(0));
		Assert.That(manip, Is.GreaterThan(nav));
		string between = src.Substring(nav, manip - nav);
		Assert.That(between, Does.Contain("var sel = selectedMeshes;"));
		Assert.That(between, Does.Not.Contain("o3d.selectedMeshes"));
		string target = src.Substring(manip, System.Math.Min(700, src.Length - manip));
		Assert.That(target, Does.Contain("var sel = selectedMeshes;"));
		Assert.That(target, Does.Contain("if (sel[i] != null) return sel[i];"));
	}

	[Test]
	public void TempDoorBytes_RestoreTheRecentExportPathIfTheWriteThrows() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs"));
		int i = src.IndexOf("public byte[] Get_3dModel_asBytes", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(1200, src.Length - i));
		int save = body.IndexOf("SaveDefaultDoor_toFile(path)", System.StringComparison.Ordinal);
		int fin = body.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(save, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(save));
		Assert.That(body.Substring(fin), Does.Contain("RestoreRecentlyExportedPath(keepRecentlyExported)"));
	}
}
