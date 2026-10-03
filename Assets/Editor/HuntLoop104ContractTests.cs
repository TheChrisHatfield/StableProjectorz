using System.IO;
using NUnit.Framework;

/// <summary>
/// Projection-mask invert and bucket fill read the main viewport before it existed.
/// </summary>
public sealed class HuntLoop104ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectionMask_SkipsMissingViewport() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ProjectionsMasking", "Projections_MaskPainter.cs");
		Assert.That(src, Does.Contain("if (MainViewport_UI.instance == null || MainViewport_UI.instance.showing != MainViewport_UI.Showing.UsualView){ return; }"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}
}
