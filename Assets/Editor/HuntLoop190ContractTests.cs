using System.IO;
using NUnit.Framework;

/// <summary>
/// Smudge cursor readback goes through the shared UV-inspect texel helper, which raycasts
/// the view camera. The old flat-UV mapper is gone.
/// </summary>
public sealed class HuntLoop190ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SmudgeReadback_UsesViewCameraRaycast() {
		string inpaint = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		string coords = Read("Assets", "_gm", "Features", "Paint", "ViewportUvInspectPaintCoords.cs");
		Assert.That(inpaint, Does.Not.Contain("UvInspectViewportUtil"));
		Assert.That(inpaint, Does.Contain("ViewportUvInspectPaintCoords.TryViewport01ToAccumTexel"));
		Assert.That(inpaint, Does.Contain("IsTexelReadInRange"));
		Assert.That(coords, Does.Contain("PaintSymmetryMesh.TryPreferredRaycast(cam, viewport01, out RaycastHit hit)"));
		Assert.That(coords, Does.Contain("accum.width < 1 || accum.height < 1"));
		Assert.That(File.Exists(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Navigation", "UvInspectViewportUtil.cs")), Is.False);
	}
}
