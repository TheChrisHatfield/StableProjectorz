using System.IO;
using NUnit.Framework;

public sealed class ViewportAspectPreviewNullGuardContractTests {

	[Test]
	public void InnerViewportAndImagePreview_SkipMissingRectAndClearSingleton() {
		string inner = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Viewport", "Main Viewport", "InnerViewport_SizeReference.cs"));
		Assert.That(inner, Does.Contain("if (_aspectFitter == null) return"));
		Assert.That(inner, Does.Contain("MainViewport_UI.instance.mainViewportRect"));
		Assert.That(inner, Does.Contain("if (instance == this) instance = null"));
		string preview = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Viewport", "Main Viewport", "ImagePreview_in_Viewport_MGR.cs"));
		Assert.That(preview, Does.Contain("if (_rawImg == null || _canvGroup == null || _aspectFitter == null) return"));
		Assert.That(preview, Does.Contain("if (instance == this) instance = null"));
	}
}
