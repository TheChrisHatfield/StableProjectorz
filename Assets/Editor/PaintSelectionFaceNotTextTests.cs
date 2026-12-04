using System.IO;
using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// Paint / Brush tool options: the selected state must be shown by the BUTTON FACE, never by bolding
/// or recoloring the label text. Also verifies the selected face is a strong enough accent mix to read.
/// </summary>
public sealed class PaintSelectionFaceNotTextTests {

	static string ReadSource(string relUnderAssets) {
		return File.ReadAllText(Path.Combine(Application.dataPath, relUnderAssets));
	}

	[TearDown]
	public void TearDown() {
		SpzUiThemeOps.ResetTheme();
	}

	[Test]
	public void ApplyRadioToggleLabel_DoesNotBoldSelectedLabel_Source() {
		string src = ReadSource(Path.Combine("_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs"));
		int start = src.IndexOf("static void ApplyRadioToggleLabel", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0), "ApplyRadioToggleLabel not found");
		int end = src.IndexOf("static Toggle MakeToolOptionsRadioToggle", start, System.StringComparison.Ordinal);
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Not.Contain("\"<b>\" + raw"), "Selected radio label must not be bolded");
	}

	[Test]
	public void PaintToolFaceColor_NomadMix_IsStrongerThanUnselected_Source() {
		string src = ReadSource(Path.Combine("_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs"));
		int start = src.IndexOf("static Color PaintToolFaceColor", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		int end = src.IndexOf("public static void ApplyPaintToolFace", start, System.StringComparison.Ordinal);
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Contain("Color.Lerp(t.controlBg, t.accent, 0.4f)"));
		Assert.That(body, Does.Contain("return on ? authoredOn : authoredOff"));
	}

	[Test]
	public void FlatToolFill_And_PaintToolFace_UseSameStrongSelectedMix_Source() {
		string paint = ReadSource(Path.Combine("_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs"));
		string brush = ReadSource(Path.Combine("_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI.cs"));
		Assert.That(paint, Does.Contain("Color.Lerp(t.controlBg, t.accent, 0.4f)"));
		Assert.That(brush, Does.Contain("Color.Lerp(t.controlBg, t.accent, 0.4f)"));
	}
}
