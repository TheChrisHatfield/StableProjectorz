using System.IO;
using NUnit.Framework;
using spz;

/// <summary>docs/specs/download-manager-2 Phase 1–2 contracts.</summary>
public sealed class DownloadManager2PhaseContractTests {

	static string Gm(params string[] parts) =>
		Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts));

	[Test]
	public void ZipEntriesStayUnder_AllowsNormalEntry(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-zipok-" + Path.GetRandomFileName());
		Directory.CreateDirectory(root);
		string zip = Path.Combine(root, "p.zip");
		string dest = Path.Combine(root, "out");
		Directory.CreateDirectory(dest);
		using(var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create)){
			var e = archive.CreateEntry("pack/run-fp16.bat");
			using(var s = e.Open()){ s.WriteByte(1); }
		}
		try {
			Assert.That(DownloadManager2Paths.ZipEntriesStayUnder(zip, dest), Is.True);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ZipEntriesStayUnder_RejectsParentEscape(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-zip-" + Path.GetRandomFileName());
		Directory.CreateDirectory(root);
		string zip = Path.Combine(root, "p.zip");
		string dest = Path.Combine(root, "out");
		Directory.CreateDirectory(dest);
		using(var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create)){
			var e = archive.CreateEntry("../escape.txt");
			using(var s = e.Open()){
				s.WriteByte(1);
			}
		}
		try {
			Assert.That(DownloadManager2Paths.ZipEntriesStayUnder(zip, dest), Is.False);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void AbsoluteExtractPath_JoinsAppFolderNotProcessCwd(){
		string abs = DownloadManager2Paths.AbsoluteExtractPath("gen3d/trellis", @"F:\AppRoot");
		Assert.That(abs.Replace('\\', '/'), Does.Contain("AppRoot"));
		Assert.That(abs.Replace('\\', '/'), Does.Contain("gen3d/trellis").IgnoreCase);
		Assert.That(DownloadManager2Paths.AbsoluteExtractPath("..\\outside", @"F:\AppRoot"), Is.Null);
		Assert.That(DownloadManager2Paths.AbsoluteExtractPath("gen3d/trellis", @"F:\AppRoot"), Is.Not.Null);
	}

	[Test]
	public void ScanInstalledSpzPacks_OneRowPerGen3dSubfolder_SkipsGradio(){
		string gen3d = Path.Combine(Path.GetTempPath(), "dm2-scan-" + Path.GetRandomFileName());
		string trellis = Path.Combine(gen3d, "trellis-stable-projectorz", "trellis-spz");
		string hunyuan = Path.Combine(gen3d, "hunyuan2-1");
		string inner = Path.Combine(hunyuan, "hunyuan2-1-spz");
		string empty = Path.Combine(gen3d, "empty-folder");
		Directory.CreateDirectory(trellis);
		Directory.CreateDirectory(Path.Combine(inner, "run-projectorz"));
		Directory.CreateDirectory(empty);
		File.WriteAllText(Path.Combine(trellis, "run-fp16.bat"), "rem");
		File.WriteAllText(Path.Combine(trellis, "run-gradio-fp16.bat"), "rem");
		File.WriteAllText(Path.Combine(inner, "run-projectorz", "run-stableprojectorz-med-vram.bat"), "rem");
		try {
			var packs = DownloadManager2Pack.ScanInstalledSpzPacks(gen3d);
			Assert.That(packs.Count, Is.EqualTo(2));
			Assert.That(packs.Exists(p => p.family == DownloadManager2PackFamily.Trellis101
				&& p.startBat.IndexOf("run-fp16.bat", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.True);
			Assert.That(packs.Exists(p => p.startBat != null
				&& p.startBat.IndexOf("gradio", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.False);
			Assert.That(packs.Exists(p => p.family == DownloadManager2PackFamily.Hunyuan21), Is.True);
		} finally {
			try { Directory.Delete(gen3d, true); } catch { }
		}
	}

	[Test]
	public void ScanInstalledSpzPacks_DisambiguatesDuplicateFamilyLabels(){
		string gen3d = Path.Combine(Path.GetTempPath(), "dm2-scan-dup-" + Path.GetRandomFileName());
		string a = Path.Combine(gen3d, "trellis-a");
		string b = Path.Combine(gen3d, "trellis-b");
		Directory.CreateDirectory(a);
		Directory.CreateDirectory(b);
		File.WriteAllText(Path.Combine(a, "run-fp16.bat"), "rem");
		File.WriteAllText(Path.Combine(b, "run-fp16.bat"), "rem");
		try {
			var packs = DownloadManager2Pack.ScanInstalledSpzPacks(gen3d);
			Assert.That(packs.Count, Is.EqualTo(2));
			Assert.That(packs[0].label, Is.Not.EqualTo(packs[1].label));
			Assert.That(packs.Exists(p => p.label.IndexOf("trellis-a", System.StringComparison.OrdinalIgnoreCase) >= 0
				|| p.label.IndexOf("trellis-b", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.True);
		} finally {
			try { Directory.Delete(gen3d, true); } catch { }
		}
	}

	[Test]
	public void PackRoot_WalksOneNested_SkipsInstaller(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-nested-" + Path.GetRandomFileName());
		string inner = Path.Combine(root, "hunyuan2-1-spz");
		string installer = Path.Combine(root, "code", "installer", "run-projectorz");
		Directory.CreateDirectory(Path.Combine(inner, "run-projectorz"));
		Directory.CreateDirectory(installer);
		File.WriteAllText(Path.Combine(inner, "run-projectorz", "run-stableprojectorz-med-vram-(RECOMMENDED).bat"), "rem");
		File.WriteAllText(Path.Combine(installer, "run-stableprojectorz.bat"), "rem");
		try {
			string pack = DownloadManager2Paths.ResolvePackRoot(root);
			Assert.That(Path.GetFullPath(pack), Is.EqualTo(Path.GetFullPath(inner)));
			Assert.That(DownloadManager2Paths.IsInstallerTree(installer), Is.True);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void PackInstall_AmpersandPath_AndGradioPortClash_FailFast(){
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("packAbs.IndexOf('&') >= 0"));
		Assert.That(hub, Does.Contain("failed: ampersand in folder path"));
		Assert.That(hub, Does.Contain("job.listenPortBusyAtLaunch){"));
		Assert.That(hub, Does.Contain("failed: port already in use"));
		var amp = new DownloadManager2Job{ phase = "failed: ampersand in folder path" };
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(amp), Does.Contain("&"));
		var portBusy = new DownloadManager2Job{ phase = "failed: port already in use" };
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(portBusy), Does.Contain("port is already in use"));
	}

	[Test]
	public void Families_FourPacks_AndUnknownIsNotHunyuan21(){
		string t = Path.Combine(Path.GetTempPath(), "dm2-fam-" + Path.GetRandomFileName());
		try {
			string t1 = Path.Combine(t, "t1");
			Directory.CreateDirectory(t1);
			File.WriteAllText(Path.Combine(t1, "run-fp16.bat"), "rem");
			Assert.That(DownloadManager2Pack.DetectFamily(t1), Is.EqualTo(DownloadManager2PackFamily.Trellis101));

			string t2 = Path.Combine(t, "t2", "run-stableprojectorz");
			Directory.CreateDirectory(t2);
			File.WriteAllText(Path.Combine(t2, "run-stableprojectorz.bat"), "rem");
			Assert.That(DownloadManager2Pack.DetectFamily(Path.Combine(t, "t2")), Is.EqualTo(DownloadManager2PackFamily.Trellis2));
			Assert.That(DownloadManager2Pack.BuildPrimary(Path.Combine(t, "t2"), DownloadManager2PackFamily.Trellis2).Count, Is.EqualTo(1));

			string h20 = Path.Combine(t, "h20", "run-projectorz_(faster)");
			Directory.CreateDirectory(h20);
			File.WriteAllText(Path.Combine(h20, "run-stableprojectorz-turbo-multiview-RECOMMENDED.bat"), "rem");
			Assert.That(DownloadManager2Pack.DetectFamily(Path.Combine(t, "h20")), Is.EqualTo(DownloadManager2PackFamily.Hunyuan20));

			string h21 = Path.Combine(t, "h21", "run-projectorz");
			Directory.CreateDirectory(h21);
			File.WriteAllText(Path.Combine(h21, "run-stableprojectorz-low-vram.bat"), "rem");
			File.WriteAllText(Path.Combine(h21, "run-stableprojectorz-med-vram-(RECOMMENDED).bat"), "rem");
			File.WriteAllText(Path.Combine(h21, "run-stableprojectorz-high-vram.bat"), "rem");
			Assert.That(DownloadManager2Pack.DetectFamily(Path.Combine(t, "h21")), Is.EqualTo(DownloadManager2PackFamily.Hunyuan21));

			var med = DownloadManager2Pack.ResolveBatFile(h21, "run-stableprojectorz-med-vram.bat");
			Assert.That(med, Does.Contain("med-vram").IgnoreCase);
			Assert.That(med, Does.Contain("RECOMMENDED").IgnoreCase);
			Assert.That(med, Does.Not.Contain("high-vram"));

			string unk = Path.Combine(t, "unk");
			Directory.CreateDirectory(unk);
			File.WriteAllText(Path.Combine(unk, "weird.bat"), "rem");
			var fam = DownloadManager2Pack.DetectFamily(unk);
			Assert.That(fam, Is.EqualTo(DownloadManager2PackFamily.Unknown));
			var primary = DownloadManager2Pack.BuildPrimary(unk, fam);
			Assert.That(primary.Exists(o => o.howToName != null && o.howToName.Contains("low-vram")), Is.False);
		} finally {
			try { Directory.Delete(t, true); } catch { }
		}
	}

	[Test]
	public void RowStillOwnsDownloadFile_AndObserveOrAttach(){
		string row = Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		string src = File.ReadAllText(row);
		int dl = src.IndexOf("Download_MGR.instance.DownloadFile");
		int obs = src.IndexOf("ObserveOrAttach");
		Assert.That(dl, Is.GreaterThanOrEqualTo(0));
		Assert.That(obs, Is.GreaterThanOrEqualTo(0));
		Assert.That(obs, Is.LessThan(dl));
		Assert.That(src, Does.Contain("IsHubAttached"));
		Assert.That(src, Does.Contain("OpenDock"));
		Assert.That(src, Does.Contain("JobLaunchOwnsPhase"));
	}

	[Test]
	public void OnDisable_SkipsCancelWhenHubAttached(){
		string row = Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		string src = File.ReadAllText(row);
		int dis = src.IndexOf("void OnDisable()");
		int end = src.IndexOf("void CancelActiveCatalogueDownload()");
		string body = src.Substring(dis, end - dis);
		Assert.That(body, Does.Contain("IsHubAttached"));
		Assert.That(body, Does.Contain("_onDownloadRepo_crtn = null"));
		Assert.That(body, Does.Contain("return"));
	}

	[Test]
	public void ResolveExistingZip_PrefersAppFolderThenRelative(){
		string app = Path.Combine(Path.GetTempPath(), "dm2-app-" + Path.GetRandomFileName());
		string relDir = Path.Combine(app, "gen3d", "pack");
		Directory.CreateDirectory(relDir);
		string zip = Path.Combine(relDir, "p.zip");
		File.WriteAllBytes(zip, new byte[]{ 1, 2, 3 });
		try {
			string hit = DownloadManager2Paths.ResolveExistingZip("gen3d/pack", "p.zip", app);
			Assert.That(hit, Is.Not.Null);
			Assert.That(File.Exists(hit), Is.True);
		} finally {
			try { Directory.Delete(app, true); } catch { }
		}
	}

	[Test]
	public void HubCancel_UsesDownloadMgrUrl_LaunchDoesNotKillPort(){
		string hub = Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs");
		string launch = Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs");
		string hubSrc = File.ReadAllText(hub);
		string launchSrc = File.ReadAllText(launch);
		Assert.That(hubSrc, Does.Contain("CancelDownload"));
		Assert.That(hubSrc, Does.Contain("Set3dConnectionEndpoint"));
		Assert.That(hubSrc, Does.Contain("lastProgress < 0f"));
		Assert.That(hubSrc, Does.Contain("FirstLivePid"));
		Assert.That(hubSrc, Does.Contain("FlushStdoutRemainder"));
		Assert.That(launchSrc, Does.Contain("cmd.exe"));
		Assert.That(launchSrc, Does.Contain(" /c "));
		Assert.That(launchSrc, Does.Not.Contain("<nul"), "hidden bat must keep a real console stdin (choice/set /p)");
		Assert.That(launchSrc, Does.Contain("CREATE_NEW_CONSOLE"));
		Assert.That(launchSrc, Does.Not.Contain("TryKillProcessesOnPort("));
		Assert.That(launchSrc, Does.Not.Contain("Process.Start"));
		string mgr = File.ReadAllText(Gm("Assets", "_gm", "Features", "Connection", "Connection_MGR.cs"));
		Assert.That(mgr, Does.Contain("Set3dConnectionEndpoint"));
		Assert.That(mgr, Does.Contain("_3d_connPanel"));
		string panel = File.ReadAllText(Gm("Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs"));
		int set = panel.IndexOf("public bool SetConnectionEndpoint");
		string setBody = panel.Substring(set, 400);
		Assert.That(setBody, Does.Contain("Trellis"));
	}

	[Test]
	public void Dock_NoFullscreenRaycast_ThemesGated(){
		string dock = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(dock, Does.Contain("RestoreBoundChromeUnder"));
		Assert.That(dock, Does.Contain("CanvasSortUnderAddonModal"));
		Assert.That(dock, Does.Contain("IsModalOpen"));
		Assert.That(dock, Does.Contain("ApplyBoundChromeCompactToolLabelTmp"));
		Assert.That(dock, Does.Contain("DownloadManager2DockDrag"));
		Assert.That(dock, Does.Contain("IBeginDragHandler"));
		Assert.That(dock, Does.Contain("IInitializePotentialDragHandler"));
		Assert.That(dock, Does.Contain("InverseTransformPoint"));
		Assert.That(dock, Does.Contain("HitsInteractiveChild"));
		Assert.That(dock, Does.Contain("OverlayCam"));
		Assert.That(dock, Does.Contain("DragHandle"));
		Assert.That(dock, Does.Contain("tmp.name == \"FoldLabel\" || tmp.name == \"Title\""));
		Assert.That(dock, Does.Contain("TitleBarHeight"));
		Assert.That(dock, Does.Contain("PlaceCardCentered"));
		Assert.That(dock, Does.Contain("anchorMin = new Vector2(0.5f, 0.5f)"));
		Assert.That(dock, Does.Not.Contain("anchorMin = new Vector2(1f, 1f)"));
		Assert.That(dock, Does.Contain("CloseBtnSize"));
		Assert.That(dock, Does.Contain("ReleaseStretchForLayout"));
		Assert.That(dock, Does.Contain("childForceExpandHeight = false"));
		Assert.That(dock, Does.Contain("ApplyCatalogMenuFace"));
		Assert.That(dock, Does.Contain("ApplyCatalogCloseChrome"));
		Assert.That(dock, Does.Contain("image (cross)"));
		Assert.That(dock, Does.Contain("HarvestCatalogChrome"));
		Assert.That(dock, Does.Contain("IsPreferredCatalogFace"));
		Assert.That(dock, Does.Contain("download button"));
		Assert.That(dock, Does.Contain("HarvestInspectFont"));
		Assert.That(dock, Does.Contain("CanShowTooltip_UI"));
		Assert.That(dock, Does.Contain("AttachTooltip"));
		Assert.That(dock, Does.Contain("FoldTip"));
		Assert.That(dock, Does.Contain("BatOptionTip"));
		Assert.That(dock, Does.Contain("StopOrCancel"));
		Assert.That(dock, Does.Contain("btn.targetGraphic = img"));
		Assert.That(dock, Does.Contain("RemoveListener(Hide)"));
		Assert.That(dock, Does.Contain("launchBusy"));
		Assert.That(dock, Does.Contain("OpenExtractInExplorer(keyPath)"));
		Assert.That(dock, Does.Contain("PruneFoldState"));
		Assert.That(dock, Does.Contain("DestroyImmediate(_spawned[i])"));
		Assert.That(dock, Does.Contain("_rebuildingCards"));
		Assert.That(dock, Does.Contain("RefreshShowCmdPill"));
		Assert.That(dock, Does.Contain("_spawned.Count == 0"));
		Assert.That(File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs")), Does.Contain("IsJobDownloadInFlight"));
		Assert.That(File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs")), Does.Contain("lastStopUiMode"));
		string tips = File.ReadAllText(Gm("Assets", "_gm", "Features", "Tooltips", "Tootlips_UI_MGR.cs"));
		Assert.That(tips, Does.Contain("LiftTooltipCanvasAbove"));
		Assert.That(tips, Does.Contain("RestoreTooltipCanvasSort"));
		Assert.That(tips, Does.Contain("sortingOrder + 1"));
		Assert.That(tips, Does.Contain("RenderMode.WorldSpace"));
		Assert.That(dock, Does.Contain("FindFirstObjectByType"));
		Assert.That(dock, Does.Not.Contain("FindObjectOfType<Gen3D_CatalogueRow_UI>"));
		Assert.That(dock, Does.Not.Contain("ApplyRoundedControlSprite"));
		Assert.That(dock, Does.Contain("stray.enabled = false"));
		Assert.That(dock, Does.Contain("cardW <= canvasRect.width"));
		Assert.That(dock, Does.Contain("EnsureViewportScrollSilo"));
		Assert.That(dock, Does.Contain("MainViewport_RaycastBlocker"));
		Assert.That(dock, Does.Contain("IScrollHandler"));
		Assert.That(dock, Does.Contain("IsPointerOverLiveCard"));
		Assert.That(dock, Does.Contain("RectangleContainsScreenPoint"));
		Assert.That(dock, Does.Contain("_card.gameObject.AddComponent<MainViewport_RaycastBlocker>"));
		Assert.That(dock, Does.Not.Contain("_canvas.gameObject.AddComponent<MainViewport_RaycastBlocker>"));
		Assert.That(dock, Does.Contain("pointerCurrentRaycast"));
		Assert.That(dock, Does.Contain("cardImg.raycastTarget = true"));
		Assert.That(dock, Does.Contain("JobsBar"));
		Assert.That(dock, Does.Contain("verticalScrollbar"));
		Assert.That(dock, Does.Contain("FoldToggle"));
		Assert.That(dock, Does.Contain("Actions"));
		Assert.That(dock, Does.Contain("_actionsExpanded"));
		Assert.That(dock, Does.Contain("Show actions"));
		Assert.That(dock, Does.Contain("Hide actions"));
		Assert.That(dock, Does.Contain("FoldLabel"));
		Assert.That(dock, Does.Contain("ScrollbarVisibility.Permanent"));
		string hover = File.ReadAllText(Gm("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs"));
		Assert.That(hover, Does.Contain("DownloadManager2Dock_UI.IsPointerOverLiveCard()"));
	}

	[Test]
	public void CatalogueJsonUrlsUnchanged(){
		string cat = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs"));
		Assert.That(cat, Does.Contain("stable-projectorz-gen3d-list"));
		Assert.That(cat, Does.Contain("avail-generators.txt"));
		Assert.That(cat, Does.Contain("AttachLandedRowsToHub"));
		Assert.That(cat, Does.Contain("RequestDockRebuild"));
		Assert.That(cat, Does.Contain("EnsureDownloadManagerButton"));
		Assert.That(cat, Does.Contain("BindDownloadManagerButton"));
		Assert.That(cat, Does.Contain("CanShowTooltip_UI"));
		Assert.That(cat, Does.Contain("face.raycastTarget = true"));
		Assert.That(cat, Does.Contain("OnOpenDownloadManager"));
		Assert.That(cat, Does.Contain("Download Manager"));
		Assert.That(cat, Does.Contain("OpenDock"));
		Assert.That(cat, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(cat, Does.Contain("RestoreBoundChromeUnder"));
		Assert.That(cat, Does.Contain("img.color = Color.white"));
		Assert.That(cat, Does.Contain("SetAsLastSibling"));
		int fetch = cat.IndexOf("foreach (var entry in data.generators)", System.StringComparison.Ordinal);
		Assert.That(fetch, Is.GreaterThanOrEqualTo(0));
		Assert.That(cat.Substring(fetch, 180), Does.Contain("AttachLandedRowsToHub"));
		int attach = cat.IndexOf("public void AttachLandedRowsToHub()", System.StringComparison.Ordinal);
		int show = cat.IndexOf("public void Show()", System.StringComparison.Ordinal);
		Assert.That(attach, Is.GreaterThanOrEqualTo(0));
		Assert.That(show, Is.GreaterThan(attach));
		string attachBody = cat.Substring(attach, show - attach);
		Assert.That(attachBody, Does.Contain("RequestDockRebuild"));
		Assert.That(attachBody, Does.Not.Contain("OpenDock"));
		int openMgr = cat.IndexOf("void OnOpenDownloadManager()", System.StringComparison.Ordinal);
		Assert.That(openMgr, Is.GreaterThanOrEqualTo(0));
		Assert.That(cat.Substring(openMgr, 220), Does.Contain("OpenDock"));
	}

	[Test]
	public void InstallRecovered_ClearsStalePipFailure_ForStatusText(){
		Assert.That(DownloadManager2InstallSignals.LooksLikeInstallRecovered(
			"Successfully installed torch-2.4.0"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikeInstallRecovered(
			"Uvicorn running on http://127.0.0.1:7960"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikeInstallRecovered(
			"Collecting numpy"), Is.False);

		// Newest line wins: a pip failure sets the flag, a later recovery line clears it, and
		// unrelated lines leave it alone.
		bool flag = false;
		flag = DownloadManager2InstallSignals.NextSawInstallFailContinued(flag, "ERROR: pip install foo failed");
		Assert.That(flag, Is.True);
		flag = DownloadManager2InstallSignals.NextSawInstallFailContinued(flag, "Collecting numpy");
		Assert.That(flag, Is.True);
		flag = DownloadManager2InstallSignals.NextSawInstallFailContinued(flag, "Successfully installed foo-1.0");
		Assert.That(flag, Is.False);

		// With the flag cleared and the server still starting, the dock shows the normal waiting text,
		// not the stale "Setup had a problem" text.
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingPing,
				new System.Collections.Generic.List<string>(),
				flag,
				true),
			Does.Contain("3D server"));
	}

	[Test]
	public void PipInstallPyFailure_Continued_NeverReadyWithoutPing(){
		Assert.That(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(
			"ERROR: pip install torch failed"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(
			"Traceback (most recent call last):  File install.py"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(
			"Starting main_api.py"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(
			"Could not find a version that satisfies pip"), Is.False);

		Assert.That(
			DownloadManager2InstallSignals.NextSpzPhase(true, true, false, 5f, true, false),
			Is.EqualTo(DownloadManager2InstallSignals.PhaseReady));
		Assert.That(
			DownloadManager2InstallSignals.NextSpzPhase(false, true, false, 40f, true, false),
			Is.EqualTo(DownloadManager2InstallSignals.PhaseInstallFailedContinued));
		Assert.That(
			DownloadManager2InstallSignals.NextSpzPhase(false, true, false, 40f, true, false),
			Is.Not.EqualTo(DownloadManager2InstallSignals.PhaseReady));
		Assert.That(
			DownloadManager2InstallSignals.NextSpzPhase(false, false, false, 10f, true, false),
			Is.EqualTo(DownloadManager2InstallSignals.PhaseInstalling));
		Assert.That(
			DownloadManager2InstallSignals.NextLaunchPhase(true, false, false, 5f, true, false, false),
			Is.EqualTo(DownloadManager2InstallSignals.PhaseBrowserReady));
		Assert.That(
			DownloadManager2InstallSignals.NextLaunchPhase(false, false, false, 40f, true, false, false),
			Is.EqualTo(DownloadManager2InstallSignals.PhaseWaitingBrowser));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingBrowser, null, false),
			Does.Contain("browser"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingBrowser, null, false),
			Does.Not.Contain("3D"));
		DownloadManager2Pack.ClassifyLaunchBat("run-stableprojectorz-med-vram.bat", out bool hySpz, out bool hyGradio);
		Assert.That(hySpz, Is.True);
		Assert.That(hyGradio, Is.False);
		DownloadManager2Pack.ClassifyLaunchBat("run-gradio.bat", out bool gSpz, out bool gGradio);
		Assert.That(gSpz, Is.False);
		Assert.That(gGradio, Is.True);
		DownloadManager2Pack.ClassifyLaunchBat("update.bat", out bool uSpz, out bool uGradio);
		Assert.That(uSpz, Is.False);
		Assert.That(uGradio, Is.False);
	}

	[Test]
	public void LauncherExit_WithoutServerStart_MustNotDetach(){
		// Pip/venv failure lines never count as the server starting.
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"ERROR: Could not install packages due to an OSError"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"No module named pip"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"The batch file cannot be found."), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"Uvicorn running on http://127.0.0.1:7960"), Is.True);
		// Pip package lines that merely mention gradio/Running must not open the detach gate.
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Collecting gradio==5.0.0"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Downloading gradio-5.0.0-py3-none-any.whl (1.2 MB)"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"INFO:     Uvicorn running on http://127.0.0.1:7960"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Running on CUDA"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Running on Windows, see https://pytorch.org"), Is.False);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Running on http://127.0.0.1:7960"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerRunning(
			"Running on local URL:  http://127.0.0.1:8080"), Is.True);
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Running on CUDA"), Is.Not.EqualTo("Server starting…"));

		// Detaching is the only way a busy job is released when a launcher exits without
		// failing, so it must stay gated on the server having actually started.
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("job.launchDetached = true;"));
		Assert.That(hub, Does.Contain("job.sawServerStarting = true;"));
		Assert.That(hub, Does.Contain("LooksLikeServerRunning(s)"));
		// Port evidence covers SPZ servers that never print a start line (uvicorn log_level=warning).
		Assert.That(hub, Does.Contain("(job.sawServerStarting || ServerPortBound(job))"));
		Assert.That(hub, Does.Contain("DownloadManager2Pack.ListenPort(job.family, job.launchIsSpz, job.launchIsGradio)"));
		// Every pack's SPZ port is 7960; browser ports come from the family table (Trellis 1.01 = 7860, others 8080).
		Assert.That(DownloadManager2Pack.SpzPort, Is.EqualTo(7960));
		Assert.That(DownloadManager2Pack.GradioPort(DownloadManager2PackFamily.Trellis101), Is.EqualTo(7860));
		Assert.That(DownloadManager2Pack.GradioPort(DownloadManager2PackFamily.Hunyuan21), Is.EqualTo(8080));
		Assert.That(DownloadManager2Pack.GradioPort(DownloadManager2PackFamily.Hunyuan20), Is.EqualTo(8080));
		Assert.That(DownloadManager2Pack.GradioPort(DownloadManager2PackFamily.Trellis2), Is.EqualTo(8080));
		Assert.That(hub, Does.Contain("? DownloadManager2InstallSignals.PhaseReady"));
	}

	[Test]
	public void DockStatus_IsShortUserLine_NotPipDump(){
		var lines = new System.Collections.Generic.List<string>{
			"Setting up environment...",
			"Portable Python:",
			@"F:\DRIVE_DOWNLOADS\Build_IL2CPP\gen3d\trellis2-spz\tools\python\python.exe",
			"NewConnectionError: Failed to establish a new connection: [Errno 11001] getaddrinfo failed",
		};
		string msg = DownloadManager2InstallSignals.UserFacingStatus(
			DownloadManager2InstallSignals.PhaseInstalling, lines, false);
		Assert.That(msg, Does.Contain("Installing"));
		Assert.That(msg, Does.Not.Contain("internet"));
		Assert.That(msg, Does.Not.Contain("getaddrinfo"));
		Assert.That(msg, Does.Not.Contain("python.exe"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingPing, lines, false),
			Does.Contain("3D server"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingPing, lines, false),
			Does.Not.Contain("internet"));
		var liveWait = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseWaitingPing,
			cmdPid = 42,
		};
		liveWait.AddLog("NewConnectionError: Failed to establish a new connection: [Errno 11001] getaddrinfo failed");
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(liveWait),
			Does.Not.Contain("internet"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(liveWait),
			Does.Not.Contain("3D server"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(liveWait),
			Does.Contain("Installing"));
		var liveFail = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseFailed,
			cmdPid = 99,
		};
		liveFail.AddLog("NewConnectionError: Failed to establish a new connection: [Errno 11001] getaddrinfo failed");
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(liveFail),
			Does.Not.Contain("internet"));
		var deadFail = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseFailed,
		};
		deadFail.AddLog("NewConnectionError: Failed to establish a new connection: [Errno 11001] getaddrinfo failed");
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(deadFail),
			Does.Not.Contain("internet"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(deadFail),
			Does.Contain("Something went wrong"));
		var detachedWait = new DownloadManager2Job{
			phase = DownloadManager2InstallSignals.PhaseWaitingPing,
			launchDetached = true,
		};
		detachedWait.AddLog("NewConnectionError: Failed to establish a new connection: [Errno 11001] getaddrinfo failed");
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(detachedWait),
			Does.Not.Contain("internet"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(detachedWait),
			Does.Not.Contain("3D server"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(detachedWait),
			Does.Contain("Installing"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus("idle", lines, false),
			Is.EqualTo("Ready to start."));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus("downloading", lines, false),
			Is.EqualTo("Downloading…"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseLaunching, lines, false),
			Is.EqualTo("Starting…"));
		lines.Add("Uvicorn running on http://127.0.0.1:7960");
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus(
				DownloadManager2InstallSignals.PhaseWaitingPing, lines, false),
			Does.Contain("3D server"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus("downloading", null, false),
			Is.EqualTo("Downloading…"));
		Assert.That(
			DownloadManager2InstallSignals.UserFacingStatus("failed: uninstall folder still on disk", null, false),
			Does.Contain("Couldn't remove the folder"));
		string dock = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("UserFacingStatus"));
		Assert.That(dock, Does.Not.Contain("job.log.GetRange"));
	}

	[Test]
	public void ActivityFromLine_MapsCommandWindowToCardLabel(){
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("  0.5/1074.1 MB (45%)"), Is.EqualTo("Downloading… ~45%"));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("Successfully installed pip-26.3"), Is.EqualTo("Packages installed."));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("Collecting torch==2.8.0+cu128"), Is.EqualTo("Installing torch…"));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(""), Is.Null);
	}

	[Test]
	public void LaunchAndMonitor_AreFamilyAgnostic(){
		// Hidden vs visible launch, stdout monitoring, and prompt reveal must not branch on pack family.
		string launch = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(launch, Does.Not.Contain("DownloadManager2PackFamily"));
		int drain = hub.IndexOf("void DrainStdoutLog(", System.StringComparison.Ordinal);
		int flush = hub.IndexOf("void FlushStdoutRemainder(", System.StringComparison.Ordinal);
		Assert.That(drain, Is.GreaterThanOrEqualTo(0));
		Assert.That(flush, Is.GreaterThan(drain));
		Assert.That(hub.Substring(drain, flush - drain), Does.Not.Contain("family"));
		Assert.That(hub, Does.Contain("LooksLikePrompt(job.stdoutRemainder)"));
		Assert.That(hub, Does.Contain("waitingForInput"));
		int launchBat = hub.IndexOf("public void LaunchBat(", System.StringComparison.Ordinal);
		int drainAt = hub.IndexOf("void DrainStdoutLog(", launchBat, System.StringComparison.Ordinal);
		Assert.That(launchBat, Is.GreaterThanOrEqualTo(0));
		Assert.That(drainAt, Is.GreaterThan(launchBat));
		Assert.That(hub.Substring(launchBat, drainAt - launchBat), Does.Contain("fileBytes.Clear()"));
	}

	[Test]
	public void HiddenStdout_LivesInTemp_NotExtractPath(){
		string launch = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		Assert.That(launch, Does.Contain("GetTempPath"));
		Assert.That(launch, Does.Contain("2>&1"));
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("is_3d_connected"));
		Assert.That(hub, Does.Contain("NextLaunchPhase"));
		Assert.That(hub, Does.Contain("ClassifyLaunchBat"));
		Assert.That(hub, Does.Contain("listenPortBusyAtLaunch"));
		Assert.That(hub, Does.Contain("RefreshListenCache"));
		Assert.That(hub, Does.Contain("sawInstallFailContinued"));
		Assert.That(hub, Does.Contain("launchDetached"));
		Assert.That(hub, Does.Contain("launcher exited; waiting for server"));
		Assert.That(hub, Does.Not.Contain("&& job.firstLaunch){"));
		Assert.That(hub, Does.Contain("PhaseUninstallBlockedByServer"));
		Assert.That(hub, Does.Contain("StartsWith(\"failed\""));
	}

	[Test]
	public void Contracts_Trellis2TwoButtons_OneCmd_ScrollPercent(){
		string t2 = Path.Combine(Path.GetTempPath(), "dm2-t2-" + Path.GetRandomFileName());
		Directory.CreateDirectory(Path.Combine(t2, "run-stableprojectorz"));
		Directory.CreateDirectory(Path.Combine(t2, "run-browser"));
		File.WriteAllText(Path.Combine(t2, "run-stableprojectorz", "run-stableprojectorz.bat"), "rem");
		File.WriteAllText(Path.Combine(t2, "run-browser", "run-gradio.bat"), "rem");
		try {
			var fam = DownloadManager2Pack.DetectFamily(t2);
			Assert.That(fam, Is.EqualTo(DownloadManager2PackFamily.Trellis2));
			Assert.That(DownloadManager2Pack.BuildPrimary(t2, fam).Count, Is.EqualTo(1));
			Assert.That(DownloadManager2Pack.BuildGradio(t2, fam).Count, Is.EqualTo(1));
			Assert.That(DownloadManager2Pack.BuildPrimary(t2, fam).Exists(o => o.howToName.Contains("low-vram")), Is.False);
		} finally {
			try { Directory.Delete(t2, true); } catch { }
		}
		string launch = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		Assert.That(launch, Does.Contain("cmd.exe"));
		Assert.That(launch, Does.Contain(" /c "));
		Assert.That(launch, Does.Not.Contain("<nul"));
		Assert.That(launch, Does.Contain("CREATE_NEW_CONSOLE"));
		Assert.That(launch, Does.Contain("SetOwnedTreeWindowsVisible"));
		Assert.That(launch, Does.Contain("CollectOwnedTreePids"));
		Assert.That(launch, Does.Contain("CreateToolhelp32Snapshot"));
		Assert.That(launch, Does.Contain("RefreshOwnedTree"));
		Assert.That(launch, Does.Contain("StopTrackedProcesses"));
		Assert.That(launch, Does.Contain("CurrentProcessId"));
		Assert.That(launch, Does.Not.Contain("environment.bat"));
		string dock = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("UserFacingStatus"));
		Assert.That(dock, Does.Contain("Pct"));
		Assert.That(dock, Does.Contain("ScrollRect"));
		Assert.That(dock, Does.Contain("if(job.extracted && !uninstalling)"));
		Assert.That(launch, Does.Contain("IsOwnedProcessRunning"));
		Assert.That(launch, Does.Contain("cmd.Length + 1024"));
		Assert.That(launch, Does.Contain("PYTHONUNBUFFERED=1"));
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("StartEntryBat"));
		int starts = 0, idx = 0;
		while((idx = hub.IndexOf("StartEntryBat", idx, System.StringComparison.Ordinal)) >= 0){
			starts++;
			idx += 8;
		}
		Assert.That(starts, Is.EqualTo(2));
		Assert.That(hub, Does.Contain("ownedPids"));
		Assert.That(hub, Does.Contain("RefreshOwnedTree"));
	}

	[Test]
	public void Phase3_OptionalGistFields_DoNotReplacePackDetect(){
		string cat = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs"));
		Assert.That(cat, Does.Contain("launch_dir"));
		Assert.That(cat, Does.Contain("public List<string> bats"));
		Assert.That(cat, Does.Contain("public int port"));
		int spawn = cat.IndexOf("void SpawnRow", System.StringComparison.Ordinal);
		string spawnBody = cat.Substring(spawn, cat.IndexOf("public void Show", spawn, System.StringComparison.Ordinal) - spawn);
		Assert.That(spawnBody, Does.Not.Contain("launch_dir"));
		Assert.That(spawnBody, Does.Not.Contain("entry.port"));
		Assert.That(spawnBody, Does.Contain("download_info = entry.download"));
		Assert.That(spawnBody, Does.Contain("extract_path"));
		Assert.That(spawnBody, Does.Contain("zip_name"));
		string pack = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Pack.cs"));
		Assert.That(pack, Does.Contain("DetectFamily"));
		Assert.That(pack, Does.Contain("Hunyuan21"));
		Assert.That(pack, Does.Contain("Trellis2"));
	}

	[Test]
	public void Tertiary_IncludesNestedRunFolderBats_NotClaimedPrimary(){
		string t = Path.Combine(Path.GetTempPath(), "dm2-tert-" + Path.GetRandomFileName());
		Directory.CreateDirectory(Path.Combine(t, "run-stableprojectorz"));
		Directory.CreateDirectory(Path.Combine(t, "run-tools"));
		File.WriteAllText(Path.Combine(t, "run-stableprojectorz", "run-stableprojectorz.bat"), "rem");
		File.WriteAllText(Path.Combine(t, "run-tools", "how-to-extra.bat"), "rem");
		File.WriteAllText(Path.Combine(t, "uninstall.bat"), "rem");
		try {
			var fam = DownloadManager2Pack.DetectFamily(t);
			Assert.That(fam, Is.EqualTo(DownloadManager2PackFamily.Trellis2));
			var tert = DownloadManager2Pack.BuildTertiary(t, fam);
			Assert.That(tert.Exists(o => o.howToName != null && o.howToName.IndexOf("how-to-extra", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.True);
			Assert.That(tert.Exists(o => o.resolvedPath != null && o.resolvedPath.IndexOf("run-stableprojectorz.bat", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.False);
			Assert.That(tert.Exists(o => o.howToName != null && o.howToName.IndexOf("uninstall", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.False);
			Assert.That(DownloadManager2Pack.FindUninstallBat(t), Does.Contain("uninstall.bat").IgnoreCase);
		} finally {
			try { Directory.Delete(t, true); } catch { }
		}
	}

	[Test]
	public void DownloadsButton_NomadGated_AndRowProgressReportsHub(){
		string open = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_Open_UI.cs"));
		Assert.That(open, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(open, Does.Contain("RestoreBoundChromeUnder"));
		Assert.That(open, Does.Contain("ApplyBoundChromeReadableBodyTmp"));
		Assert.That(open, Does.Contain("MatchInvitationTypeface"));
		Assert.That(open, Does.Contain("enableAutoSizing = false"));
		Assert.That(open, Does.Not.Contain("Mathf.Min(srcTmp.fontSize"));
		Assert.That(open, Does.Contain("WireDownloadsButton"));
		Assert.That(open, Does.Contain("PlaceUnderCatalogue"));
		Assert.That(open, Does.Contain("CanShowTooltip_UI"));
		Assert.That(open, Does.Contain("SetActive(showInvite)"));
		Assert.That(open, Does.Contain("Download Manager"));
		Assert.That(open, Does.Contain("DownloadManager_Invitation"));
		Assert.That(open, Does.Contain("OnOpenDownloads"));
		Assert.That(open, Does.Contain("targetGraphic"));
		Assert.That(open, Does.Not.Contain("PinDownloadsOffInvitation"));
		Assert.That(open, Does.Not.Contain("catRt.anchoredPosition ="));
		Assert.That(open, Does.Not.Contain("inv.sizeDelta"));
		string row = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs"));
		Assert.That(row, Does.Contain("JobBlocksCatalogGet"));
		Assert.That(row, Does.Contain("PhaseUninstalled"));
		Assert.That(row, Does.Contain("ReportDownloadProgress"));
		Assert.That(row, Does.Contain("mirrors == null"));
		Assert.That(row, Does.Contain("IsHubAttached(_download_info.extract_path)"));
		Assert.That(row, Does.Contain("onlyZip"));
		Assert.That(row, Does.Contain("ResolvedExtractDir"));
		Assert.That(row, Does.Contain("PhaseCancelled"));
		Assert.That(row, Does.Contain("GetFileName"));
		Assert.That(row, Does.Contain("CurrentUrlIndex = 0"));
		string hubLaunch = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hubLaunch, Does.Contain("bat outside pack folder"));
		Assert.That(hubLaunch, Does.Contain("BeginUninstall"));
		Assert.That(hubLaunch, Does.Contain("FindUninstallBatFromExtract"));
		Assert.That(hubLaunch, Does.Contain("nextPidProbeUnscaled"));
		string packSrc = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Pack.cs"));
		Assert.That(packSrc, Does.Contain("IsUninstallBatName"));
		Assert.That(packSrc, Does.Contain("FindUninstallBat"));
		string launchSrc2 = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		Assert.That(launchSrc2, Does.Contain("EndConnect(ar)"));
		string paths = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Paths.cs"));
		Assert.That(paths, Does.Contain("StaysUnderDirectory"));
	}

	[Test]
	public void MissingGistExtras_StillObserveAndR40Family(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/x", "x.zip", "X", null), Is.True);
		string t = Path.Combine(Path.GetTempPath(), "dm2-miss-" + Path.GetRandomFileName());
		Directory.CreateDirectory(t);
		File.WriteAllText(Path.Combine(t, "run-fp16.bat"), "rem");
		try {
			Assert.That(DownloadManager2Pack.DetectFamily(t), Is.EqualTo(DownloadManager2PackFamily.Trellis101));
			Assert.That(DownloadManager2Pack.BuildPrimary(t, DownloadManager2PackFamily.Trellis101)
				.Exists(o => o.howToName != null && o.howToName.Contains("med-vram")), Is.False);
		} finally {
			try { Directory.Delete(t, true); } catch { }
		}
	}
}
