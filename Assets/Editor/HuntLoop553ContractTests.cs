using System.IO;
using NUnit.Framework;

/// <summary>The main viewport wrote camera textures into raw images that were not assigned yet.</summary>
public sealed class HuntLoop553ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewportLateUpdate_SkipsMissingTexturesAndImages() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs");
		Assert.That(src, Does.Contain("if (ct == null)"));
		Assert.That(src, Does.Contain("if (_mainCamera_rawImg != null)"));
		Assert.That(src, Does.Contain("_depthCamera_rawImg?.ShowTexture_dontOwn"));
	}
}
