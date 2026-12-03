using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Phase 1 hub: persistent singleton next to Download_MGR; one job per extract_path.
/// Spec: docs/specs/download-manager-2.
/// </summary>
public sealed class DownloadManager2HubContractTests {

	static string HubPath => Path.Combine(
		Directory.GetCurrentDirectory(),
		"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs");

	static string DownloadMgrPath => Path.Combine(
		Directory.GetCurrentDirectory(),
		"Assets", "_gm", "_Core", "IO", "Download", "Download_MGR.cs");

	[Test]
	public void HubFile_SitsBesideDownloadMgr(){
		Assert.That(File.Exists(HubPath), Is.True);
		Assert.That(File.Exists(DownloadMgrPath), Is.True);
		Assert.That(Path.GetDirectoryName(HubPath), Is.EqualTo(Path.GetDirectoryName(DownloadMgrPath)));
	}

	[Test]
	public void LiveMeter_PumpsEachTickWithoutCardRebuild(){
		string hub = File.ReadAllText(HubPath);
		Assert.That(hub, Does.Contain("PumpLiveMeters"));
		Assert.That(hub, Does.Not.Contain("Mathf.Abs(progress - prev) >= 0.05f"));
		Assert.That(hub, Does.Contain("ThreadPool.QueueUserWorkItem"));
		Assert.That(hub, Does.Contain("extractGen"));
		Assert.That(hub, Does.Contain("Interlocked.Increment(ref job.extractGen)"));
		string dock = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("public void PumpLiveMeters"));
		Assert.That(dock, Does.Contain("JobLiveBind"));
		string mgr = File.ReadAllText(DownloadMgrPath);
		Assert.That(mgr, Does.Contain("DownloadHandlerFile"));
		Assert.That(mgr, Does.Contain("removeFileOnAbort"));
		Assert.That(mgr, Does.Contain("TryDeleteDownloadFile"));
		Assert.That(mgr, Does.Contain("onProgress?.Invoke(p01)"));
		Assert.That(mgr, Does.Contain("ResolveProgress01(request.downloadProgress"));
	}

	[Test]
	public void Dock_OneCanvas_AndTitleCloseX(){
		string dock = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("static DownloadManager2Dock_UI s_instance"));
		Assert.That(dock, Does.Contain("ReapDuplicateCanvases"));
		Assert.That(dock, Does.Contain("FindObjectsOfTypeAll<DownloadManager2Dock_UI>"));
		Assert.That(dock, Does.Contain("IsLiveSceneDock"));
		Assert.That(dock, Does.Contain("scene.IsValid"));
		Assert.That(dock, Does.Contain("CloseX"));
		Assert.That(dock, Does.Contain("EnsureTitleClose"));
		Assert.That(dock, Does.Contain("HideSingleton"));
		Assert.That(dock, Does.Contain("needsCards"));
		string hubClose = File.ReadAllText(HubPath);
		Assert.That(hubClose, Does.Contain("HideSingleton"));
		Assert.That(hubClose, Does.Contain("_jobs.Count > n"));
		string hub = File.ReadAllText(HubPath);
		Assert.That(hub, Does.Contain("DownloadManager2Dock_UI.Ensure()"));
	}

	[Test]
	public void HubSource_DoesNotOwnDownloadFile(){
		string src = File.ReadAllText(HubPath);
		Assert.That(src, Does.Contain("ObserveOrAttach"));
		Assert.That(src, Does.Contain("class DownloadManager2"));
		Assert.That(src, Does.Not.Contain("DownloadFile("));
		Assert.That(src, Does.Not.Contain("UnityWebRequest"));
		Assert.That(src, Does.Contain("DestroyImmediate(this)"));
		Assert.That(src, Does.Contain("CancelDownload"));
		Assert.That(src, Does.Contain("HideFlags.DontSave"));
		Assert.That(src, Does.Contain("cmdPid == 0"));
		Assert.That(src, Does.Contain("PhaseCancelled"));
		Assert.That(src, Does.Contain("if(!job.launchDetached){ return; }"));
	}

	[Test]
	public void StopOrCancel_OneControl_GetVsProcess(){
		var idle = new DownloadManager2Job{ phase = "idle" };
		Assert.That(DownloadManager2.JobHasStoppableWork(idle), Is.False);
		Assert.That(DownloadManager2.JobHasCancelableGet(idle), Is.False);

		var dl = new DownloadManager2Job{ phase = "downloading" };
		Assert.That(DownloadManager2.JobHasCancelableGet(dl), Is.True);
		Assert.That(DownloadManager2.JobHasStoppableWork(dl), Is.True);

		var unzip = new DownloadManager2Job{ phase = "idle", extractState = 1 };
		Assert.That(DownloadManager2.JobHasCancelableGet(unzip), Is.True);

		var leftoverExtracted = new DownloadManager2Job{ phase = "downloading", extracted = true };
		Assert.That(DownloadManager2.JobHasCancelableGet(leftoverExtracted), Is.False);

		var uninstalling = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseUninstalling,
			uninstalling = true,
			extractState = 1,
		};
		Assert.That(DownloadManager2.JobHasCancelableGet(uninstalling), Is.False);
		Assert.That(DownloadManager2.JobBlocksCatalogGet(uninstalling), Is.True);
		Assert.That(DownloadManager2.JobBlocksCatalogGet(dl), Is.False);
		Assert.That(DownloadManager2.StopUiMode(leftoverExtracted), Is.EqualTo(0));

		var run = new DownloadManager2Job{ phase = DownloadManager2InstallSignals.PhaseLaunching, cmdPid = 42 };
		Assert.That(DownloadManager2.JobHasCancelableGet(run), Is.False);
		Assert.That(DownloadManager2.JobHasStoppableWork(run), Is.True);
		Assert.That(DownloadManager2.StopUiMode(run), Is.EqualTo(2));
		var detached = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseWaitingPing,
			launchDetached = true,
		};
		Assert.That(DownloadManager2.JobHasStoppableWork(detached), Is.True);
		Assert.That(DownloadManager2.StopUiMode(detached), Is.EqualTo(2));
		Assert.That(DownloadManager2.JobLaunchOwnsPhase(detached), Is.True);
		Assert.That(DownloadManager2.JobLaunchOwnsPhase(idle), Is.False);
		Assert.That(DownloadManager2.JobBlocksNewLaunch(detached), Is.True);
		Assert.That(DownloadManager2.JobBlocksNewLaunch(idle), Is.False);
		var ready = new DownloadManager2Job{ phase = DownloadManager2InstallSignals.PhaseReady };
		Assert.That(DownloadManager2.JobLaunchOwnsPhase(ready), Is.True);
		Assert.That(DownloadManager2.JobBlocksNewLaunch(ready), Is.False);
		var failedLaunch = new DownloadManager2Job{ phase = DownloadManager2InstallSignals.PhaseFailed };
		Assert.That(DownloadManager2.JobLaunchOwnsPhase(failedLaunch), Is.False);

		string dock = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("StopOrCancel"));
		Assert.That(dock, Does.Not.Contain("MakePill(actionsGo.transform, \"Cancel\""));
		Assert.That(dock, Does.Not.Contain("MakePill(actionsGo.transform, \"Stop\", \"Stop\""));
		string hub = File.ReadAllText(HubPath);
		Assert.That(hub, Does.Contain("lastStopUiMode"));
		Assert.That(hub, Does.Contain("JobHasCancelableGet"));
		Assert.That(hub, Does.Contain("StopUiMode"));
		Assert.That(hub, Does.Contain("RequestUninstall"));
		Assert.That(hub, Does.Contain("BeginUninstall"));
		Assert.That(hub, Does.Contain("FinishUninstallFolderRoute"));
		Assert.That(hub, Does.Contain("ApplyUninstallDeleteResult"));
		Assert.That(hub, Does.Contain("_jobs.Remove"));
		Assert.That(hub, Does.Contain("uninstallLive"));
		Assert.That(hub, Does.Contain("JobBlocksCatalogGet"));
		Assert.That(hub, Does.Contain("ExtractWorkerAbandoned"));
		Assert.That(hub, Does.Contain("JobHasOwnedProcess"));
		Assert.That(hub, Does.Contain("JobLaunchOwnsPhase"));
		Assert.That(hub, Does.Contain("JobBlocksNewLaunch"));
		Assert.That(hub, Does.Contain("JobExtractMaySetPhase"));
		Assert.That(dock, Does.Contain("job.launchDetached"));
		Assert.That(hub, Does.Contain("RequestDockRebuild"));
		int reqRebuild = hub.IndexOf("public void RequestDockRebuild()", System.StringComparison.Ordinal);
		int closeDock = hub.IndexOf("public void CloseDock()", System.StringComparison.Ordinal);
		Assert.That(reqRebuild, Is.GreaterThanOrEqualTo(0));
		Assert.That(closeDock, Is.GreaterThan(reqRebuild));
		string rebuildBody = hub.Substring(reqRebuild, closeDock - reqRebuild);
		Assert.That(rebuildBody, Does.Contain("ScheduleDockRebuild"));
		Assert.That(rebuildBody, Does.Not.Contain("OpenDock"));
		Assert.That(hub, Does.Contain("launchDetached"));
		Assert.That(hub, Does.Contain("SetActiveMirror"));
		Assert.That(hub, Does.Contain("ReportDownloadProgress"));
		Assert.That(hub, Does.Contain("_rebuildQueued"));
		Assert.That(hub, Does.Contain("uninstallDeleteState"));
		Assert.That(dock, Does.Contain("Uninstall"));
	}

	[Test]
	public void Uninstall_RefusesWithoutConfirmPopup_AndWarnsWhenRunning(){
		string hub = File.ReadAllText(HubPath);
		int req = hub.IndexOf("public void RequestUninstall(", System.StringComparison.Ordinal);
		int beg = hub.IndexOf("public void BeginUninstall(", System.StringComparison.Ordinal);
		Assert.That(req, Is.GreaterThanOrEqualTo(0));
		Assert.That(beg, Is.GreaterThan(req));
		string body = hub.Substring(req, beg - req);
		// The no-popup path must refuse, not fall through to BeginUninstall.
		Assert.That(body, Does.Contain("uninstall refused: confirmation popup missing"));
		Assert.That(body, Does.Contain("runningNow"));
	}

	[Test]
	public void MirrorSwitch_TracksAllStartedUrls_AndUninstallCancelsThem(){
		string hub = File.ReadAllText(HubPath);
		Assert.That(hub, Does.Contain("startedMirrorUrls.Add(url)"));
		Assert.That(hub, Does.Contain("static void CancelAllMirrorDownloads("));
		int beg = hub.IndexOf("public void BeginUninstall(", System.StringComparison.Ordinal);
		int fin = hub.IndexOf("void FinishUninstallFolderRoute(", System.StringComparison.Ordinal);
		Assert.That(beg, Is.GreaterThanOrEqualTo(0));
		Assert.That(fin, Is.GreaterThan(beg));
		Assert.That(hub.Substring(beg, fin - beg), Does.Contain("CancelAllMirrorDownloads(job)"));
		int cancel = hub.IndexOf("public void CancelDownload(string extract_path)", System.StringComparison.Ordinal);
		Assert.That(hub.Substring(cancel, 400), Does.Contain("CancelAllMirrorDownloads(job)"));
	}

	[Test]
	public void UninstallBat_HasFifteenMinuteCeiling_ThatStopsAndDeletes(){
		string hub = File.ReadAllText(HubPath);
		Assert.That(hub, Does.Contain("uninstallBatCeilingSeconds = 900f"));
		int upd = hub.IndexOf("uninstallBatCeilingSeconds = 900f", System.StringComparison.Ordinal);
		Assert.That(hub.Substring(upd, 400), Does.Contain("StopLaunch(job.extract_path)"));
	}

	[Test]
	public void TryDeleteExtractTree_RemovesOnePack_RefusesContainers(){
		string app = Path.Combine(Path.GetTempPath(), "dm2-del-" + Path.GetRandomFileName());
		string gen3d = Path.Combine(app, "Build_IL2CPP", "gen3d");
		string pack = Path.Combine(gen3d, "trellis");
		Directory.CreateDirectory(pack);
		File.WriteAllText(Path.Combine(pack, "run.bat"), "rem");
		try {
			// Containers must survive a bad catalogue entry.
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(gen3d, app), Is.False);
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(Path.Combine(app, "Build_IL2CPP"), app), Is.False);
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(app, app), Is.False);
			Assert.That(Directory.Exists(gen3d), Is.True);
			Assert.That(File.Exists(Path.Combine(pack, "run.bat")), Is.True);
			// A real pack folder is removed.
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(pack, app), Is.True);
			Assert.That(Directory.Exists(pack), Is.False);
			Assert.That(Directory.Exists(gen3d), Is.True);
		} finally {
			if(Directory.Exists(app)){ Directory.Delete(app, true); }
		}
	}

	[Test]
	public void Uninstall_StopsPackLocalImagesBeforeFolderDelete(){
		string hub = File.ReadAllText(HubPath);
		int finish = hub.IndexOf("void FinishUninstallFolderRoute(", System.StringComparison.Ordinal);
		int queue = hub.IndexOf("ThreadPool.QueueUserWorkItem", finish, System.StringComparison.Ordinal);
		int stop = hub.IndexOf("StopProcessesWithImageUnder(abs)", queue, System.StringComparison.Ordinal);
		int stash = hub.IndexOf("DownloadManager2ModelCache.Stash(", queue, System.StringComparison.Ordinal);
		int del = hub.IndexOf("DownloadManager2Paths.TryDeleteExtractTree(abs, app)", queue, System.StringComparison.Ordinal);
		Assert.That(finish, Is.GreaterThanOrEqualTo(0));
		Assert.That(stop, Is.GreaterThan(queue), "pack-local python must be stopped on the delete worker");
		Assert.That(stash, Is.GreaterThan(stop), "TRELLIS.2 stash after handles are released");
		Assert.That(del, Is.GreaterThan(stash), "folder delete after stash");
		string worker = hub.Substring(queue, hub.IndexOf("OpenDock();", queue, System.StringComparison.Ordinal) - queue);
		Assert.That(worker, Does.Contain("i < 10"));
		Assert.That(worker, Does.Contain("finally"));
		Assert.That(worker, Does.Contain("uninstallDeleteState = gone ? 2 : 3"));
		string launch = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		Assert.That(launch, Does.Contain("StopProcessesWithImageUnder"));
		Assert.That(launch, Does.Contain("QueryFullProcessImageNameW"));
		Assert.That(launch, Does.Contain("StripExtendedPathPrefix"));
		Assert.That(launch, Does.Contain("underPack.Contains(ppid)"));
		Assert.That(launch, Does.Not.Contain("TryKillProcessesOnPort("));
		string paths = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Paths.cs"));
		int delFn = paths.IndexOf("public static bool TryDeleteExtractTree(", System.StringComparison.Ordinal);
		int firstWipe = paths.IndexOf("Directory.Delete(abs, true)", delFn, System.StringComparison.Ordinal);
		int clearRo = paths.IndexOf("ClearReadOnlyUnder(abs)", delFn, System.StringComparison.Ordinal);
		Assert.That(firstWipe, Is.GreaterThan(delFn));
		Assert.That(clearRo, Is.GreaterThan(firstWipe), "do not walk the whole pack before the first delete try");
	}

	[Test]
	public void TryDeleteExtractTree_RemovesUnlockedSiblingsWhenOneFileIsHeld(){
		string app = Path.Combine(Path.GetTempPath(), "dm2-lock-" + Path.GetRandomFileName());
		string pack = Path.Combine(app, "gen3d", "trellis2");
		Directory.CreateDirectory(pack);
		string held = Path.Combine(pack, "held.bin");
		string free = Path.Combine(pack, "free.bin");
		File.WriteAllText(held, "x");
		File.WriteAllText(free, "y");
		try {
			using(var fs = new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None)){
				Assert.That(DownloadManager2Paths.TryDeleteExtractTree(pack, app), Is.False);
				Assert.That(File.Exists(held), Is.True, "locked file stays");
				Assert.That(File.Exists(free), Is.False, "unlocked sibling must still be removed");
			}
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(pack, app), Is.True);
			Assert.That(Directory.Exists(pack), Is.False);
		} finally {
			try { if(Directory.Exists(app)){ Directory.Delete(app, true); } } catch { }
		}
	}

	[Test]
	public void Uninstall_FindsVendorBat_AndRefusesAppFolderDelete(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-un-" + Path.GetRandomFileName());
		Directory.CreateDirectory(root);
		string pack = Path.Combine(root, "gen3d", "pack");
		Directory.CreateDirectory(pack);
		File.WriteAllText(Path.Combine(pack, "uninstall.bat"), "rem");
		try {
			Assert.That(DownloadManager2Pack.IsUninstallBatName("uninstall.bat"), Is.True);
			Assert.That(DownloadManager2Pack.FindUninstallBat(pack), Does.Contain("uninstall.bat").IgnoreCase);
			string nested = Path.Combine(root, "gen3d", "outer", "inner");
			Directory.CreateDirectory(Path.Combine(nested, "run-projectorz"));
			File.WriteAllText(Path.Combine(nested, "run-projectorz", "run-stableprojectorz-low-vram.bat"), "rem");
			File.WriteAllText(Path.Combine(nested, "uninstall.bat"), "rem");
			string outer = Path.Combine(root, "gen3d", "outer");
			Assert.That(DownloadManager2Pack.FindUninstallBatFromExtract(outer), Does.Contain("uninstall.bat").IgnoreCase);
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(root, root), Is.False);
			Assert.That(DownloadManager2Paths.TryDeleteExtractTree(pack, root), Is.True);
			Assert.That(Directory.Exists(pack), Is.False);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void JobTable_Remove_DropsDialogueSoReattachIsFresh(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/a", "a.zip", "A", "https://a"), Is.True);
		Assert.That(table.Count, Is.EqualTo(1));
		Assert.That(table.Remove("gen3d/a"), Is.True);
		Assert.That(table.Count, Is.EqualTo(0));
		Assert.That(table.IsHubAttached("gen3d/a"), Is.False);
		Assert.That(table.ObserveOrAttach("gen3d/a", "a.zip", "A", "https://a"), Is.True);
		Assert.That(table.Count, Is.EqualTo(1));
	}

	[Test]
	public void ObserveOrAttach_MissingExtractOrZip_Refused(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("", "pack.zip", "Trellis", "https://x"), Is.False);
		Assert.That(table.ObserveOrAttach("gen3d/trellis", "", "Trellis", "https://x"), Is.False);
		Assert.That(table.ObserveOrAttach(null, "pack.zip", "Trellis", "https://x"), Is.False);
		Assert.That(table.Count, Is.EqualTo(0));
	}

	[Test]
	public void ObserveOrAttach_SameExtractPath_DoesNotDuplicate(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("Build_IL2CPP/gen3d/trellis", "t.zip", "Trellis", "https://info"), Is.True);
		Assert.That(table.ObserveOrAttach(@"Build_IL2CPP\gen3d\trellis\", "t.zip", "Trellis", "https://info"), Is.True);
		Assert.That(table.Count, Is.EqualTo(1));
		Assert.That(table.IsHubAttached("Build_IL2CPP/gen3d/trellis"), Is.True);
	}

	[Test]
	public void ObserveOrAttach_TwoExtractPaths_TwoDialogues(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/a", "a.zip", "A", "https://a"), Is.True);
		Assert.That(table.ObserveOrAttach("gen3d/b", "b.zip", "B", "https://b"), Is.True);
		Assert.That(table.Count, Is.EqualTo(2));
	}

	[Test]
	public void ObserveOrAttach_ZipName_UsesFileNameOnly(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/a", @"folder\pack.zip", "A", "https://a"), Is.True);
		Assert.That(table.TryGet("gen3d/a", out var job), Is.True);
		Assert.That(job.zip_name, Is.EqualTo("pack.zip"));
	}
}
