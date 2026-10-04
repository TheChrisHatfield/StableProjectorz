using System.IO;
using NUnit.Framework;

public sealed class PaintStrokeAndHdrSphereNullGuardContractTests {

	[Test]
	public void StrokeAndHdr_TolerateMissingRibbonInputAndLabels() {
		string painter = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "MaskPainter.cs"));
		Assert.That(painter, Does.Contain("SD_WorkflowOptionsRibbon_UI.instance != null"));
		Assert.That(painter, Does.Contain("? SD_WorkflowOptionsRibbon_UI.instance.maskBrushOpacity"));

		string dummy = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_DummyTextMaker.cs"));
		Assert.That(dummy, Does.Contain("if (_text != null)"));
		Assert.That(dummy, Does.Contain("if (_cam == null){ return; }"));
		Assert.That(dummy, Does.Contain("if (_cam != null){ _cam.targetTexture = null; }"));

		string hdr = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs"));
		Assert.That(hdr, Does.Contain("HDR sphere: SD input panel is not ready."));
		Assert.That(hdr, Does.Contain("if (payload == null)"));
		Assert.That(hdr, Does.Contain("if (artTex == null){ yield break; }"));
		Assert.That(hdr, Does.Contain("SetIsTileable_from_script(false)"));
	}
}
