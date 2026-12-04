using System.IO;
using NUnit.Framework;

/// <summary>
/// Default (builtin) Add-on Manager must reuse the Settings chrome: sliced Settings button frame,
/// Settings TMP font, and one beige button family instead of the old green/yellow/blue bar.
/// Nomad must keep its own gated path (silo).
/// </summary>
public sealed class AddonManagerDefaultSettingsLookContractTests {

	static string ReadSource(string fileName, string folder) {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", folder, fileName);
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void SettingsUi_ExposesSharedFrameSpriteAndFont() {
		string settings = ReadSource("Settings_UI.cs", "Settings");
		Assert.That(settings, Does.Contain("public Sprite SharedButtonFrameSprite => _settingsToggleFrameSprite;"),
			"Add-on Manager needs the authored Settings button frame.");
		Assert.That(settings, Does.Contain("public TMP_FontAsset SharedUiFont"),
			"Add-on Manager needs the Settings TMP font.");
	}

	[Test]
	public void AddonManager_DefaultButtons_UseSettingsFrameAndDarkLabel() {
		string ui = ReadSource("AddonManager_UI.cs", "AddonSystem");
		Assert.That(ui, Does.Contain("kSettingsButtonFrame = new Color(0.7951481f"),
			"Default header buttons must use the Settings beige frame tint.");
		Assert.That(ui, Does.Contain("img.sprite = settingsFace;"),
			"AddBarButton must apply the Settings sliced sprite.");
		Assert.That(ui, Does.Contain("tx.font = settingsFont;"),
			"AddBarButton labels must use the Settings font.");
		Assert.That(ui, Does.Not.Contain("new Color(46f / 255f, 204f / 255f, 113f / 255f, 1f),"),
			"Old green Load-addons fill must not return on the default theme.");
		Assert.That(ui, Does.Not.Contain("new Color(242f / 255f, 202f / 255f, 80f / 255f, 1f),"),
			"Old yellow Save fill must not return on the default theme.");
	}

	[Test]
	public void AddonManager_SettingsFontPass_IsGatedToDefaultTheme() {
		string ui = ReadSource("AddonManager_UI.cs", "AddonSystem");
		Assert.That(ui, Does.Contain("void ApplySettingsFontUnderPanelIfAuthored()"),
			"Font pass helper must exist.");
		Assert.That(ui, Does.Contain("if (SpzUiThemeOps.ShouldRecolorBoundChrome || _panel == null) return;"),
			"Font pass must no-op under Nomad so the theme silo keeps its own font path.");
		int calls = 0;
		int idx = 0;
		while ((idx = ui.IndexOf("ApplySettingsFontUnderPanelIfAuthored();", idx, System.StringComparison.Ordinal)) >= 0) {
			calls++;
			idx += 1;
		}
		Assert.That(calls, Is.GreaterThanOrEqualTo(2),
			"Font pass must run on the default theme branch and after list rebuild (rows).");
	}
}
