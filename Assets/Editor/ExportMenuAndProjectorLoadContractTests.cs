using System.IO;
using NUnit.Framework;

public sealed class ExportMenuAndProjectorLoadContractTests {

	[Test]
	public void ExportMenuAndProjectors_SkipAMissingPiece() {
		string export = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Save Load Import Export", "ExportSave_UI_MGR.cs"));
		Assert.That(export, Does.Contain("if (button == null) return;"));
		Assert.That(export, Does.Contain("if (_optionSlideOut_hoverAreas != null)"));
		Assert.That(export, Does.Not.Contain("_optionSlideOut_hoverAreas.ForEach"));

		string cams = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"));
		Assert.That(cams, Does.Contain("if (vc == null || vc.fovMgr == null) continue;"));

		string proj = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCameras_MGR.cs"));
		Assert.That(proj, Does.Contain("skipped one projector while loading"));
		Assert.That(proj, Does.Contain("if (_projCamera_PREFAB == null) return;"));
	}
}
