using System.IO;
using NUnit.Framework;

/// <summary>
/// Save and mask setup threw when a POV list, destroyed projector mesh, or POV toggle was missing.
/// </summary>
public sealed class HuntLoop61ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SaveAndMasks_SkipMissingPovsMeshesAndToggles() {
		string archive = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(archive, Does.Contain("this.povs = povs ?? new List<CameraPovInfo>()"));
		Assert.That(archive, Does.Contain("povInfos != null && povInfos.povs != null"));
		Assert.That(archive, Does.Contain("povs[i] == null || povs[i].wasEnabled==false"));

		string masks = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_Masks.cs");
		Assert.That(masks, Does.Contain("myGenData.povInfos?.povs"));
		Assert.That(masks, Does.Not.Contain("myGenData.povInfos.povs.Count"));

		string proj = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs");
		Assert.That(proj, Does.Contain("if (m != null)"));
		Assert.That(proj, Does.Contain("ModelsHandler_3D.instance == null || mesh_ids == null"));
		Assert.That(proj, Does.Not.Contain("_myMeshes.ForEach"));

		string ribbon = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs");
		Assert.That(ribbon, Does.Contain("if (_editPOV_toggles[i] != null)"));
		Assert.That(ribbon, Does.Contain("if (_editPOV_toggles[0] != null)"));
	}
}
