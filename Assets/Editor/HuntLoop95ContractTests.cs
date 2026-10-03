using System.IO;
using NUnit.Framework;

/// <summary>
/// Pen pressure and depth sampling assumed a ribbon and a non-zero camera far plane.
/// </summary>
public sealed class HuntLoop95ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PenPressure_SkipsMissingRibbonAndZeroFarPlane() {
		string src = Read("Assets", "_gm", "Features", "Paint", "MaskPainter.cs");
		Assert.That(src, Does.Contain("if (pressureRibbon == null) return;"));
		Assert.That(src, Does.Contain("if (far <= 0.0001f) return 0f;"));
		Assert.That(src, Does.Contain("if (_pressureBrushSizeCurve != null)"));
	}
}
