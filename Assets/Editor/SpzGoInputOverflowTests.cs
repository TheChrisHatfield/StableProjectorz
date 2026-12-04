using System.IO;
using NUnit.Framework;

/// <summary>
/// Editable path fields must not use Ellipsis overflow (truncates caret/selection on long paths).
/// They must clip with Text Area + RectMask2D so Overflow does not paint past the panel.
/// </summary>
public sealed class SpzGoInputOverflowTests {

	[Test]
	public void AddTextInput_SourceUsesOverflowNotEllipsisOnEditableText() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		Assert.That(File.Exists(path), Is.True, "AddonUI_MGR.cs must be readable for contract check.");
		string src = File.ReadAllText(path);
		int addText = src.IndexOf("public string AddTextInput(");
		Assert.That(addText, Is.GreaterThanOrEqualTo(0));
		int nextMethod = src.IndexOf("public string AddDropdown(", addText);
		Assert.That(nextMethod, Is.GreaterThan(addText));
		string body = src.Substring(addText, nextMethod - addText);
		Assert.That(body, Does.Contain("LooksLikeUrlField"),
			"URL-labeled fields should get an https placeholder, not Path…");
		Assert.That(body, Does.Contain("https://"),
			"URL fields need an https://… placeholder hint.");
		Assert.That(body, Does.Contain("TextOverflowModes.Overflow"),
			"Editable InputField text must use Overflow so long exchange paths stay editable.");
		int editableOverflow = body.LastIndexOf("text.overflowMode = TextOverflowModes.Overflow");
		Assert.That(editableOverflow, Is.GreaterThan(0));
		Assert.That(body, Does.Contain("RectMask2D"),
			"Text Area must RectMask2D-clip long paths inside the field bounds.");
		Assert.That(body, Does.Contain("textViewport"),
			"TMP_InputField.textViewport must point at the masked Text Area.");
		Assert.That(body, Does.Contain("\"Text Area\""),
			"Expected a Text Area child under InputField for clipping.");
		Assert.That(body, Does.Contain("QueueTextValueNotify"),
			"Text keystrokes must debounce. A notify per character starved map clicks.");
		Assert.That(body, Does.Not.Contain("SendValueChangeToPython(addonId, changedId, \"text\""),
			"The text listener must not open an HTTP call on every character.");
	}

	[Test]
	public void AddTextInput_ReadOnlyGrowNotes_UseTallerCapAndTighterLines() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		string src = File.ReadAllText(path);
		int addText = src.IndexOf("public string AddTextInput(");
		Assert.That(addText, Is.GreaterThanOrEqualTo(0));
		int nextMethod = src.IndexOf("public string AddDropdown(", addText);
		string body = src.Substring(addText, nextMethod - addText);
		// Read-only notes get a taller drag cap; editable prompts keep the 480px cap.
		Assert.That(body, Does.Contain("float growMax = (grow && readOnly) ? 1400f : 480f;"),
			"Read-only grow notes must allow a taller resize cap than editable prompts.");
		Assert.That(body, Does.Contain("growField.maxFieldHeight = growMax;"),
			"The grow field must receive the computed cap.");
		// Tighter line spacing only for read-only notes, not the editable prompt.
		Assert.That(body, Does.Contain("if (grow && readOnly)"),
			"Line spacing change must be gated to read-only grow fields.");
		Assert.That(body, Does.Contain("text.lineSpacing = -10f;"),
			"Read-only notes must tighten bullet line spacing, gated to read-only grow fields.");
	}
}
