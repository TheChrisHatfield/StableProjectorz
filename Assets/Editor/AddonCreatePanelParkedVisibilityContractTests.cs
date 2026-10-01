using System.IO;
using NUnit.Framework;

/// <summary>
/// create_panel must report parked/visible; migrate give-up must reset when ribbon appears.
/// </summary>
public sealed class AddonCreatePanelParkedVisibilityContractTests {

	[Test]
	public void CreatePanel_SocketReportsParkedFlag() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		string src = File.ReadAllText(path);
		int create = src.IndexOf("case \"spz.ui.create_panel\":", System.StringComparison.Ordinal);
		Assert.That(create, Is.GreaterThan(0));
		int next = src.IndexOf("case \"spz.ui.add_button\":", create, System.StringComparison.Ordinal);
		string body = src.Substring(create, next - create);
		Assert.That(body, Does.Contain("IsPanelParkedOffRibbon"));
		Assert.That(body, Does.Contain("[\"parked\"]"));
		Assert.That(body, Does.Contain("[\"visible\"]"));
	}

	[Test]
	public void RibbonMigrate_ResetsAfterGiveUpWhenRibbonAppears() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("IsPanelParkedOffRibbon"));
		Assert.That(src, Does.Contain("Ribbon became available after migrate give-up"));
		int req = src.IndexOf("public void RequestMigrateParkedPanelsNow()", System.StringComparison.Ordinal);
		int next = src.IndexOf("void TryMigrateParkedPanelsNow()", req, System.StringComparison.Ordinal);
		string body = src.Substring(req, next - req);
		Assert.That(body, Does.Contain("_ribbonMigrateRounds = 0"),
			"Pref flip / late request must clear give-up counter.");
	}

	[Test]
	public void TryMigrateParkedPanelsNow_LeavesDisabledParkedForUnloadGetValue() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void TryMigrateParkedPanelsNow()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(900, src.Length - i));
		Assert.That(body, Does.Contain("IsAddonEnabledStatic(parked.addonId)"));
		Assert.That(body, Does.Not.Contain("Discarding parked panel for disabled"),
			"Migrate must not Destroy parked panels while SoftLoad HTTP unload still needs get_value.");
		Assert.That(body, Does.Contain("continue;"));
	}

	[Test]
	public void TryCreateRibbonShellNow_MigratesParkedAfterShellReady() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("bool TryCreateRibbonShellNow(string addonId)", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int j = src.IndexOf("void StartEnsureRibbonShellWhenReady", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("RequestMigrateParkedPanelsNow()"),
			"Late CoEnsure shell must migrate parked create_panel widgets");
		Assert.That(body, Does.Contain("parked create_panel"));
	}

	[Test]
	public void ActivateAddonShell_RetriesMigrateWhenEmpty() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void ActivateAddonShellContentOrPlaceholder", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(900, src.Length - i));
		Assert.That(body, Does.Contain("RequestMigrateParkedPanelsNow()"));
		Assert.That(body.IndexOf("RequestMigrateParkedPanelsNow()", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("EnsureNativeFallbackUiWhenPythonMissing", System.StringComparison.Ordinal)));
	}

	[Test]
	public void CreatePanel_AdoptsParkedBeforeCreatingDuplicate_Source() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("TryAdoptParkedPanelForCreate"));
		int create = src.IndexOf("public string CreatePanel(", System.StringComparison.Ordinal);
		Assert.That(create, Is.GreaterThanOrEqualTo(0));
		int adopt = src.IndexOf("TryAdoptParkedPanelForCreate", create, System.StringComparison.Ordinal);
		int making = src.IndexOf("Creating panel content under", create, System.StringComparison.Ordinal);
		Assert.That(adopt, Is.GreaterThan(create));
		Assert.That(adopt, Is.LessThan(making), "must adopt parked before creating a duplicate shell panel");
		int adoptFn = src.IndexOf("GameObject TryAdoptParkedPanelForCreate(", System.StringComparison.Ordinal);
		int adoptEnd = src.IndexOf("void PurgeParkedForAddon(", adoptFn, System.StringComparison.Ordinal);
		string adoptBody = src.Substring(adoptFn, adoptEnd - adoptFn);
		Assert.That(adoptBody, Does.Contain("RecycleAddonPanelForPythonRebuild(best, title)"),
			"Adopting a parked Texture Synthesis panel must drop croissant widgets before Python re-adds Subject/LoRA.");
		Assert.That(src, Does.Contain("void RecycleAddonPanelForPythonRebuild("));
		Assert.That(src, Does.Contain("RecycleAddonPanelForPythonRebuild(go, title)"));
		int recycleGo = src.IndexOf("RecycleAddonPanelForPythonRebuild(go, title)", System.StringComparison.Ordinal);
		int ensureAfter = src.IndexOf("EnsureAddonPanelScrollForCreate(addonId, go)", recycleGo, System.StringComparison.Ordinal);
		int applyAfter = src.IndexOf("SpzUiThemeOps.ApplyToAddonUiRoot(go)", recycleGo, System.StringComparison.Ordinal);
		Assert.That(ensureAfter, Is.GreaterThan(recycleGo));
		Assert.That(applyAfter, Is.GreaterThan(ensureAfter),
			"In-shell reload must recreate the add-on scroll after wiping widgets, then Nomad-theme it.");
		Assert.That(src, Does.Contain("EnsureAddonPanelScrollForCreate("),
			"SPZ GO reload must not get AddonScrollView beside SpzGoScrollView.");
		int firstCreate = src.IndexOf("Creating panel content under", System.StringComparison.Ordinal);
		int firstEnsure = src.IndexOf("EnsureAddonPanelScrollForCreate(addonId, panelObj)", firstCreate, System.StringComparison.Ordinal);
		int firstApply = src.IndexOf("SpzUiThemeOps.ApplyToAddonUiRoot(panelObj)", firstCreate, System.StringComparison.Ordinal);
		Assert.That(firstEnsure, Is.GreaterThan(firstCreate));
		Assert.That(firstApply, Is.GreaterThan(firstEnsure),
			"First create_panel must build the scroll before Nomad themes the root.");
	}
}
