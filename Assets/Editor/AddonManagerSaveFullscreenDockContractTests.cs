using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Save settings in Add-on Manager must rebuild the RibbonOnlyFullscreen FULL/SRN + OPEN RIGHT
/// dock. A visible-but-broken dock made CoEnsure no-op until a manual disable→enable.
/// </summary>
public sealed class AddonManagerSaveFullscreenDockContractTests {

	static string Read(string relativeUnderAssets) {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", relativeUnderAssets);
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void OnSaveAddonSettings_RebuildsRibbonOnlyFullscreenDock() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int method = src.IndexOf("void OnSaveAddonSettings()", System.StringComparison.Ordinal);
		Assert.That(method, Is.GreaterThan(0));
		int next = src.IndexOf("bool GetDraftEnabled(", method, System.StringComparison.Ordinal);
		string body = src.Substring(method, next - method);
		Assert.That(body, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Save settings must rebuild FULL/SRN after the manager shell flush, not during it.");
		Assert.That(src, Does.Contain("while (_flushShellLayoutCo != null)"),
			"Dock rebuild must wait for CoFlushAddonManagerShellLayoutNextFrames.");
	}

	[Test]
	public void ClosePanel_RefitsRibbonOnlyFullscreenDock() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int method = src.IndexOf("public void ClosePanel()", System.StringComparison.Ordinal);
		Assert.That(method, Is.GreaterThan(0));
		int next = src.IndexOf("void ScheduleRefitFullscreenDockAfterClose()", method, System.StringComparison.Ordinal);
		string body = src.Substring(method, next - method);
		Assert.That(body, Does.Contain("ScheduleRefitFullscreenDockAfterClose()"),
			"Close must re-fit the dock after skipped modal-layout ticks.");
		Assert.That(src, Does.Contain("RefitRibbonOnlyFullscreenDockAfterHostUi()"));
	}

	[Test]
	public void AddonMgr_ExposesRebuildAndRefitDockAfterHostUi() {
		Assert.That(typeof(Addon_MGR).GetMethod("RebuildRibbonOnlyFullscreenDockAfterHostUi"), Is.Not.Null);
		Assert.That(typeof(Addon_MGR).GetMethod("RefitRibbonOnlyFullscreenDockAfterHostUi"), Is.Not.Null);
		string src = Read("_gm/Features/AddonSystem/Addon_MGR.cs");
		int rebuild = src.IndexOf("public void RebuildRibbonOnlyFullscreenDockAfterHostUi()", System.StringComparison.Ordinal);
		Assert.That(rebuild, Is.GreaterThan(0));
		string body = src.Substring(rebuild, System.Math.Min(700, src.Length - rebuild));
		Assert.That(body, Does.Contain("RebuildAllDocksAfterHostUi()"));
		Assert.That(body, Does.Contain("StartEnsureRibbonOnlyFullscreenViewportDock()"),
			"Rebuild must re-kick ensure so a missing dock after tear still attaches.");
	}

	[Test]
	public void FullSrnDock_SkipsAdaptiveGapWhileAddonManagerModalOpen() {
		string src = Read("_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		int update = src.IndexOf("void Update()", System.StringComparison.Ordinal);
		Assert.That(update, Is.GreaterThan(0));
		string body = src.Substring(update, System.Math.Min(1200, src.Length - update));
		Assert.That(body, Does.Contain("!AddonManager_UI.IsModalOpen"),
			"FULL/SRN must skip adaptive gap while the manager overlay is up, without returning from Update.");
		Assert.That(src, Does.Contain("RebuildAllDocksAfterHostUi()"));
		Assert.That(src, Does.Contain("RefitBuiltDocksAfterHostUi()"));
		Assert.That(src, Does.Contain("genTmp.color.grayscale"),
			"Leave must not copy Nomad-light Gen Art TMP onto peach FULL/SRN.");
		Assert.That(src, Does.Contain("c.gameObject == gbm.gameObject"),
			"Rebuild must keep the Gen Art strip host and tear inactive workflow copies.");
		int gap = src.IndexOf("void ApplyAdaptiveBottomGap(", System.StringComparison.Ordinal);
		Assert.That(gap, Is.GreaterThan(0));
		string gapBody = src.Substring(gap, System.Math.Min(400, src.Length - gap));
		Assert.That(gapBody, Does.Contain("AddonManager_UI.IsModalOpen"),
			"Build-time adaptive gap must not lock spacer from overlay world corners.");
	}

	[Test]
	public void Rescan_RebuildsDockAfterListRefresh() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int i = src.IndexOf("public void RescanAndRefreshAddonsList()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		int j = src.IndexOf("public void RefreshAddonsList()", i + 1, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Header Refresh flush is the same visible-but-broken dock class as Save.");
	}

	[Test]
	public void OnLoadAddonsNow_RebuildsDockAfterListRefresh() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int i = src.IndexOf("void OnLoadAddonsNow()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		int j = src.IndexOf("void OnSaveAddonSettings()", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Load Now RefreshAddonsList flush is the same visible-but-broken dock class as Save.");
	}

	[Test]
	public void GenerateFinished_RefitsVisibleFullscreenDock() {
		string src = Read("_gm/Features/AddonSystem/Addon_MGR.cs");
		int i = src.IndexOf("void OnGenerateFinished_MaybeRestoreFullscreenDock(", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(700, src.Length - i));
		Assert.That(body, Does.Contain("RefitBuiltDocksAfterHostUi()"),
			"Visible-but-broken FULL/SRN after Gen Art cancel-strip churn must refit, not skip.");
	}

	[Test]
	public void InstallAddon_RebuildsDockAfterListRefresh() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int folder = src.IndexOf("InstallAddonFromFolder(", System.StringComparison.Ordinal);
		int zip = src.IndexOf("InstallAddonFromZip(", System.StringComparison.Ordinal);
		Assert.That(folder, Is.GreaterThan(0));
		Assert.That(zip, Is.GreaterThan(0));
		string folderCb = src.Substring(folder, 500);
		string zipCb = src.Substring(zip, 500);
		Assert.That(folderCb, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Folder install list refresh must rebuild FULL/SRN after flush.");
		Assert.That(zipCb, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Zip install list refresh must rebuild FULL/SRN after flush.");
	}

	[Test]
	public void OpenPanelAndUninstall_RebuildDockAfterFlush() {
		string src = Read("_gm/Features/AddonSystem/AddonManager_UI.cs");
		int open = src.IndexOf("public void OpenPanel()", System.StringComparison.Ordinal);
		int close = src.IndexOf("public void ClosePanel()", open, System.StringComparison.Ordinal);
		string openBody = src.Substring(open, close - open);
		Assert.That(openBody, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Opening the manager ForceUpdateCanvases the same way Save does.");
		int remove = src.IndexOf("RemoveAddon(addonId,", System.StringComparison.Ordinal);
		Assert.That(remove, Is.GreaterThan(0));
		string removeCb = src.Substring(remove, 450);
		Assert.That(removeCb, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Uninstall list refresh must rebuild FULL/SRN after flush.");
		int deferred = src.IndexOf("IEnumerator CoRefreshAddonsListDeferred()", System.StringComparison.Ordinal);
		string defBody = src.Substring(deferred, 280);
		Assert.That(defBody, Does.Contain("ScheduleRebuildFullscreenDockAfterShellFlush()"),
			"Dial-driven list refresh flush must rebuild FULL/SRN.");
	}
}
