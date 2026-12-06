using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using spz;
using spz.NeuMatEx;

/// <summary>
/// cmp-71 / Q3: NeuMatEx job buttons and status text are gated Nomad chrome.
/// The panel-level RestoreBoundChromeUnder must unwind them on the builtin default, and the builtin default must never be recoloured.
/// </summary>
public sealed class NeuMatExNomadSiloRestoreContractTests {

	[TearDown]
	public void TearDown() {
		SpzUiThemeOps.ResetTheme();
	}

	[Test]
	public void JobButtonAndStatus_ThemedThenRestoredUnderPanelRoot() {
		var root = new GameObject("NeuMatExSiloPanel", typeof(RectTransform));
		root.SetActive(false);
		try {
			var btnGo = new GameObject("JobBtn", typeof(RectTransform), typeof(Image), typeof(Button));
			btnGo.transform.SetParent(root.transform, false);
			var img = btnGo.GetComponent<Image>();
			var btn = btnGo.GetComponent<Button>();
			Color authoredColor = new Color(0.1f, 0.2f, 0.3f, 1f);
			img.color = authoredColor;
			ColorBlock authoredBlock = btn.colors;

			var txtGo = new GameObject("Status", typeof(RectTransform));
			txtGo.transform.SetParent(root.transform, false);
			var tmp = txtGo.AddComponent<TextMeshProUGUI>();
			tmp.font = TMP_Settings.defaultFontAsset;
			Color authoredText = tmp.color;

			Assert.That(SpzUiThemeOps.TryApplyTheme("p1-experiment", new Newtonsoft.Json.Linq.JObject {
				["control_bg"] = "#292A2EFF",
				["accent"] = "#F2CA50FF",
				["text_primary"] = "#E3E2E7FF",
				["corner_radius"] = 0,
			}, "replace", out string err), Is.True, err);

			SpzUiThemeOps.ApplyBoundChromeSelectable(btn, NeuMatExAddonManagerChrome.ButtonFace, NeuMatExAddonManagerChrome.ButtonAccent);
			SpzUiThemeOps.ApplyBoundChromeTmp(tmp, NeuMatExAddonManagerChrome.TextToken, 12f);

			SpzUiThemeOps.ResetTheme();
			SpzUiThemeOps.RestoreBoundChromeUnder(root.transform);

			Assert.That(img.color, Is.EqualTo(authoredColor));
			Assert.That(btn.colors.normalColor, Is.EqualTo(authoredBlock.normalColor));
			Assert.That(btn.colors.highlightedColor, Is.EqualTo(authoredBlock.highlightedColor));
			Assert.That(tmp.color, Is.EqualTo(authoredText));
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void BuiltinDefault_NeuMatExChromeCallsDoNotRecolour() {
		SpzUiThemeOps.ResetTheme();
		Assert.That(SpzUiThemeOps.ShouldRecolorBoundChrome, Is.False);
		var txtGo = new GameObject("StatusDefault", typeof(RectTransform));
		try {
			var tmp = txtGo.AddComponent<TextMeshProUGUI>();
			tmp.font = TMP_Settings.defaultFontAsset;
			Color before = tmp.color;
			SpzUiThemeOps.ApplyBoundChromeTmp(tmp, NeuMatExAddonManagerChrome.TextToken, 12f);
			Assert.That(tmp.color, Is.EqualTo(before));
		}
		finally {
			Object.DestroyImmediate(txtGo);
		}
	}

	[Test]
	public void Source_NeuMatExChrome_UsesGatedHelpersOnly() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs"));
		Assert.That(src.Contains("SpzUiThemeOps.ApplyBoundChromeSelectable("), Is.True);
		Assert.That(src.Contains("SpzUiThemeOps.ApplyBoundChromeTmp("), Is.True);
		Assert.That(src.Contains("ColorBlock"), Is.False, "NeuMatEx chrome must not mutate ColorBlock directly");
		// Only the two authored builtin colours (panel + job button face) may be assigned directly, both at construction.
		int directColor = System.Text.RegularExpressions.Regex.Matches(src, @"\.color\s*=").Count;
		Assert.That(directColor, Is.EqualTo(2), "new direct Graphic colour writes need a gated helper or a review");
	}
}
