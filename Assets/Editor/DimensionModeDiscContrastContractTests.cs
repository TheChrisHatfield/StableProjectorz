using System.IO;
using NUnit.Framework;

/// <summary>
/// Left-column SD/3D/UV/BG discs: keep global Nomad control_bg dark; only lift idle discs slightly
/// toward text_primary. Selected uses the classic accent lerp — not a bright app-wide scheme.
/// </summary>
public sealed class DimensionModeDiscContrastContractTests {

	[Test]
	public void FlatDisc_LocalIdleLiftOnly_NotGlobalBrightScheme() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Layouts", "Viewport (MainView)", "DimensionMode_MGR.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		int i = src.IndexOf("static void ApplyFlatDisc(", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(900, src.Length - i));
		Assert.That(body, Does.Contain("Color.Lerp(t.controlBg, t.accent, 0.22f)"),
			"selected disc uses classic accent lerp on dark control_bg");
		Assert.That(body, Does.Contain("Color.Lerp(t.controlBg, t.textPrimary, 0.22f)"),
			"unselected disc gets a slight local lift only");
		Assert.That(body, Does.Not.Contain("Color.Lerp(t.textPrimary, t.accent"),
			"do not brighten selected discs to near-white (global scheme feel)");
		Assert.That(body, Does.Not.Contain(": t.controlBg;"),
			"do not paint unselected discs with raw control_bg only");
	}
}
