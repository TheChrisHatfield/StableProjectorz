using System.IO;
using NUnit.Framework;

/// <summary>
/// Project load and focus used to throw on a missing selection list or a destroyed mesh slot.
/// </summary>
public sealed class HuntLoop62ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectLoadAndBounds_SkipMissingMeshesAndSelection() {
		string helper = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs");
		Assert.That(helper, Does.Contain("savedSelection != null"));
		Assert.That(helper, Does.Contain("if (mesh == null || sl == null) continue"));
		Assert.That(helper, Does.Contain("meshID_to_mesh[sl.unique_id] = mesh"));
		Assert.That(helper, Does.Not.Contain("new HashSet<ushort>(_modelsHandler_SL.selectedMeshes )"));
		Assert.That(helper, Does.Not.Contain("o3d.meshes.ForEach"));
		Assert.That(helper, Does.Contain("The mesh is already committed"));
		Assert.That(helper, Does.Not.Contain("OnError(\"UDIM scan failed:"));

		string handler = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		Assert.That(handler, Does.Contain("if (m == null) continue"));
		Assert.That(handler, Does.Contain("if (o3d.meshes[i] == null) continue"));
		Assert.That(handler, Does.Not.Contain("o3d.meshes.ForEach"));

		string box = Read("Assets", "_gm", "Features", "3D Models", "Objs3D_Container.cs");
		Assert.That(box, Does.Contain("if (m == null) continue"));
		Assert.That(box, Does.Contain("if (selectedMeshes == null) return new Bounds()"));

		string cn = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(cn, Does.Contain("if (u != null)"));
		Assert.That(cn, Does.Contain("u.OnRefresh_WebuiInfo_Complete()"));
		Assert.That(cn, Does.Not.Contain("_controlNet_units.ForEach"));
	}
}
