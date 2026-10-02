using System.IO;
using NUnit.Framework;

/// <summary>
/// Background paint divided by a zero viewport or mask height and read the 3D ribbon when it was absent.
/// </summary>
public sealed class HuntLoop88ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BackgroundPaint_SkipsZeroAspectAndMissingRibbon() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BG painter", "Background_Painter.cs");
		Assert.That(src, Does.Contain("if (viewRect.height <= 0.0001f || maskRes.y == 0)"));
		Assert.That(src, Does.Contain("if (orib == null) return strength"));
		Assert.That(src, Does.Contain("if (bgHeight <= 0.0001f) return 1f"));
		Assert.That(src, Does.Contain("if (mask_wh.y == 0) return"));
	}
}
