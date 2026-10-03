using System.IO;
using NUnit.Framework;

/// <summary>
/// Art icon seed/clone/upscale-hover/delight must not NRE on dummy icons or missing input panel.
/// </summary>
public sealed class IconUIArtActionNullGuardContractTests {

	[Test]
	public void CopySeedCloneHoverDelight_GuardGenDataAndManagers() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(File.Exists(path), Is.True);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("if (_genData == null || SD_InputPanel_UI.instance == null) return;"));
		Assert.That(src, Does.Contain("if (_genData == null) return;"));
		Assert.That(src, Does.Contain("if (tex == null || ImagePreview_in_Viewport_MGR.instance == null) return;"));
		Assert.That(src, Does.Contain("if (_genData == null || Delight_MGR.instance == null) return;"));
		Assert.That(src, Does.Not.Contain("SD_InputPanel_UI.instance.PasteSeedValue( _genData.seed() )"));
		Assert.That(src, Does.Not.Contain("Delight_MGR.instance.ReduceShadows_ShadowR( _genData )"));
	}
}
