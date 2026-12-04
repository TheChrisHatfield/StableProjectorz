using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// Contract tests for Blender-like Add-on Manager host prefs (show_in_command_ribbon).
/// </summary>
public sealed class AddonManagerPrefsRibbonTests {

	[Test]
	public void AddonMgr_ExposesShowInCommandRibbonHostPrefKey() {
		Assert.That(Addon_MGR.PrefKeyShowInCommandRibbon, Is.EqualTo("show_in_command_ribbon"));
	}

	[Test]
	public void AddonMgr_ExposesReorderFoldoutsHostPrefKey() {
		Assert.That(Addon_MGR.PrefKeyReorderFoldouts, Is.EqualTo("reorder_foldouts"));
		Assert.That(Addon_MGR.ShouldReorderFoldoutsStatic("StaticSubjectOrbitSPZ"), Is.False);
		Assert.That(typeof(Addon_MGR).GetMethod("ShouldReorderFoldouts", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("SetReorderFoldouts", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
	}

	[Test]
	public void AddonMgr_ShouldShowInCommandRibbon_DefaultTrueWhenNoInstance() {
		Assert.That(Addon_MGR.ShouldShowInCommandRibbonStatic("GpuFlowSPZ"), Is.True);
	}

	[Test]
	public void AddonMgr_ShouldShowInCommandRibbon_RibbonOnlyFullscreenAlwaysFalse() {
		Assert.That(Addon_MGR.ShouldShowInCommandRibbonStatic(Addon_MGR.RibbonOnlyFullscreenAddonId), Is.False);
	}

	[Test]
	public void AddonMgr_ExposesPrefsApis() {
		Assert.That(typeof(Addon_MGR).GetMethod("GetAddonPrefBool", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("SetAddonPrefBool", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("PersistAddonPrefsNow", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("SetShowInCommandRibbon", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("ShouldShowInCommandRibbon", BindingFlags.Instance | BindingFlags.Public), Is.Not.Null);
	}

	[Test]
	public void AddonInfo_HasPrefsBagField() {
		var field = typeof(Addon_MGR.AddonInfo).GetField("prefs", BindingFlags.Instance | BindingFlags.Public);
		Assert.That(field, Is.Not.Null);
		Assert.That(field.FieldType.Name, Is.EqualTo("JObject"));
	}

	[Test]
	public void AddonUiMgr_CreatePanelGatesOnShouldShowInCommandRibbon() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/AddonUI_MGR.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("ShouldShowInCommandRibbonStatic"));
		Assert.That(src, Does.Contain("forceParkHiddenRibbon"));
		Assert.That(src, Does.Contain("CountParkedAwaitingRibbonShow"));
	}

	[Test]
	public void CommandRibbon_ExposesRemovePreservingContent() {
		var method = typeof(CommandRibbon_UI).GetMethod(
			"RemoveAddonPanelPreservingContent",
			BindingFlags.Instance | BindingFlags.Public);
		Assert.That(method, Is.Not.Null);
		Assert.That(method.GetParameters().Length, Is.EqualTo(1));
	}

	[Test]
	public void AddonManagerUi_HasExpandablePreferencesAndRibbonToggle() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/AddonManager_UI.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("ExpandChevron"));
		Assert.That(src, Does.Contain("PreferencesCard"));
		Assert.That(src, Does.Contain("AddonSummary"));
		Assert.That(src, Does.Contain("AddonVersion"));
		Assert.That(src, Does.Contain("AddonAuthor"));
		Assert.That(src, Does.Contain("PreferencesBody"));
		Assert.That(src, Does.Contain("PrefRow_ShowInRibbon"));
		Assert.That(src, Does.Contain("PrefRow_ReorderFoldouts"));
		Assert.That(src, Does.Contain("LockHostPrefDialRow"));
		Assert.That(src, Does.Contain("ClearHostPrefDialRowBg"));
		Assert.That(src, Does.Contain("Reorder panel sections"));
		Assert.That(src, Does.Contain("StaticSubjectOrbitAddonId"));
		Assert.That(src, Does.Contain("SetReorderFoldouts"));
		Assert.That(src, Does.Contain("PrefsDropdownHeader"));
		Assert.That(src, Does.Contain("ShowInRibbonToggle"));
		Assert.That(src, Does.Contain("Show in Command Ribbon"));
		Assert.That(src, Does.Contain("ApplyResponsivePrefsDropdownLayout"));
		Assert.That(src, Does.Contain("PersistAddonPrefsNow"));
		Assert.That(src, Does.Contain("SetShowInCommandRibbon"));
		Assert.That(src, Does.Not.Contain("Preferences ▾"),
			"Preferences label button removed — chevron expands host prefs.");
	}

	[Test]
	public void AddonMgr_PrefsPersistKeyInSource() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_MGR.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("spz.addons.prefsByIdJson.v1"));
		Assert.That(src, Does.Contain("ApplyAddonPrefsFromPlayerPrefsOnFirstDiscover"));
		Assert.That(src, Does.Contain("PrefKeyReorderFoldouts"));
	}

	[Test]
	public void AddonMgr_MarkAddonLoadFailed_SeedsNativeEvenWhenRibbonHidden() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_MGR.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		const string seedCall = "EnsureNativeFallbackUiWhenPythonMissing(addonId, force: true)";
		Assert.That(src, Does.Contain(seedCall));
		int seedIdx = src.IndexOf(seedCall, StringComparison.Ordinal);
		Assert.That(seedIdx, Is.GreaterThan(0));
		// Within MarkAddonLoadFailed native branch: shell gated by ribbon pref; seed always runs after.
		string window = src.Substring(Math.Max(0, seedIdx - 400), Math.Min(500, src.Length - Math.Max(0, seedIdx - 400)));
		Assert.That(window, Does.Contain("if (ShouldShowInCommandRibbon(addonId))"));
		Assert.That(window, Does.Contain("EnsureRibbonShellForEnabledAddon(addonId)"));
		Assert.That(window, Does.Contain("AddonUI_MGR.instance != null"));
	}

	[Test]
	public void AddonMgr_GetAddonPrefBoolStatic_HonorsDefaultWhenInstanceNull() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_MGR.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("if (instance == null)\r\n\t\t\t\treturn defaultValue;")
			.Or.Contain("if (instance == null)\n\t\t\t\treturn defaultValue;"));
		Assert.That(src, Does.Not.Contain(
			"return instance != null && instance.GetAddonPrefBool(addonId, key, defaultValue);"));
	}

	[Test]
	public void AddonMgr_RibbonPrefSync_OnlyWhenAddonEnabled() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_MGR.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("&& IsAddonEnabled(addonId))"));
		Assert.That(src, Does.Contain("SyncRibbonTabWithEnabledState(addonId)"));
		int syncIdx = src.IndexOf(
			"if (string.Equals(key, PrefKeyShowInCommandRibbon, StringComparison.Ordinal)",
			StringComparison.Ordinal);
		Assert.That(syncIdx, Is.GreaterThan(0));
		string window = src.Substring(syncIdx, Math.Min(280, src.Length - syncIdx));
		Assert.That(window, Does.Contain("IsAddonEnabled(addonId)"));
	}

	[Test]
	public void AddonUiMgr_CreatePanel_ForceParkStripsRibbonShellFirst() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/AddonUI_MGR.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("forceParkHiddenRibbon && commandRibbon != null"));
		Assert.That(src, Does.Contain("RemoveAddonPanelPreservingContent(addonId)"));
		int forceIdx = src.IndexOf("forceParkHiddenRibbon && commandRibbon != null", StringComparison.Ordinal);
		Assert.That(forceIdx, Is.GreaterThan(0));
		int createIdx = src.IndexOf("GetOrCreatePanelForAddon(addonId, title)", forceIdx, StringComparison.Ordinal);
		Assert.That(createIdx, Is.GreaterThan(forceIdx), "ribbon strip must run before GetOrCreate when parking");
	}

	[Test]
	public void AddonMgr_EnableAndBulkEnsure_MigrateParkedWhenShowingRibbon() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_MGR.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("RequestMigrateParkedPanelsNow()"));
		// EnableAddon show-branch and bulk ensure both migrate.
		int enableIdx = src.IndexOf("public void EnableAddon(string addonId)", StringComparison.Ordinal);
		Assert.That(enableIdx, Is.GreaterThan(0));
		string enableWindow = src.Substring(enableIdx, Math.Min(900, src.Length - enableIdx));
		Assert.That(enableWindow, Does.Contain("RequestMigrateParkedPanelsNow()"));
		int bulkIdx = src.IndexOf("void EnsureRibbonShellsForAllEnabledAddons()", StringComparison.Ordinal);
		Assert.That(bulkIdx, Is.GreaterThan(0));
		string bulkWindow = src.Substring(bulkIdx, Math.Min(450, src.Length - bulkIdx));
		Assert.That(bulkWindow, Does.Contain("RequestMigrateParkedPanelsNow()"));
	}

	[Test]
	public void AddonUiMgr_ParkedHiddenRibbon_DoesNotStartMigrateCoroutine() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/AddonUI_MGR.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("Only retry migrate when a ribbon tab is expected"));
		Assert.That(src, Does.Contain("if (!Addon_MGR.ShouldShowInCommandRibbonStatic(addonId))"));
		int ensureIdx = src.IndexOf("void EnsureParkedEntry(string addonId, string title, GameObject panel)", StringComparison.Ordinal);
		Assert.That(ensureIdx, Is.GreaterThan(0));
		string window = src.Substring(ensureIdx, Math.Min(500, src.Length - ensureIdx));
		Assert.That(window, Does.Contain("ShouldShowInCommandRibbonStatic(addonId)"));
		Assert.That(window, Does.Contain("return;"));
	}
}
