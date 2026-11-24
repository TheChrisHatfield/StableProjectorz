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
		Assert.That(obs, Is.GreaterThan(dl));
		Assert.That(src, Does.Contain("IsHubAttached"));
		Assert.That(src, Does.Contain("OpenDock"));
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
		Assert.That(hubSrc, Does.Contain("IsOwnedProcessRunning"));
		Assert.That(hubSrc, Does.Contain("FlushStdoutRemainder"));
		Assert.That(launchSrc, Does.Contain("cmd.exe"));
		Assert.That(launchSrc, Does.Contain(" /c "));
		Assert.That(launchSrc, Does.Contain("<nul"));
		Assert.That(launchSrc, Does.Not.Contain("TryKillProcessesOnPort"));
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
		Assert.That(dock, Does.Not.Contain("MainViewport_RaycastBlocker"));
	}

	[Test]
	public void CatalogueJsonUrlsUnchanged(){
		string cat = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs"));
		Assert.That(cat, Does.Contain("stable-projectorz-gen3d-list"));
		Assert.That(cat, Does.Contain("avail-generators.txt"));
		Assert.That(cat, Does.Contain("AttachLandedRowsToHub"));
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
	}

	[Test]
	public void HiddenStdout_LivesInTemp_NotExtractPath(){
		string launch = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Launch.cs"));
		Assert.That(launch, Does.Contain("GetTempPath"));
		Assert.That(launch, Does.Contain("2>&1"));
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("is_3d_connected"));
		Assert.That(hub, Does.Contain("NextSpzPhase"));
		Assert.That(hub, Does.Contain("sawInstallFailContinued"));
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
		Assert.That(launch, Does.Contain("<nul"));
		Assert.That(launch, Does.Not.Contain("environment.bat"));
		string dock = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("Log"));
		Assert.That(dock, Does.Contain("Pct"));
		Assert.That(dock, Does.Contain("ScrollRect"));
		Assert.That(dock, Does.Contain("if(job.extracted)"));
		Assert.That(launch, Does.Contain("IsOwnedProcessRunning"));
		Assert.That(launch, Does.Contain("cmd.Length + 1024"));
		string hub = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("StartEntryBat"));
		int starts = 0, idx = 0;
		while((idx = hub.IndexOf("StartEntryBat", idx, System.StringComparison.Ordinal)) >= 0){
			starts++;
			idx += 8;
		}
		Assert.That(starts, Is.EqualTo(1));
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
	[Test]
	public void Tertiary_IncludesNestedRunFolderBats_NotClaimedPrimary(){
		string t = Path.Combine(Path.GetTempPath(), "dm2-tert-" + Path.GetRandomFileName());
		Directory.CreateDirectory(Path.Combine(t, "run-stableprojectorz"));
		Directory.CreateDirectory(Path.Combine(t, "run-tools"));
		File.WriteAllText(Path.Combine(t, "run-stableprojectorz", "run-stableprojectorz.bat"), "rem");
		File.WriteAllText(Path.Combine(t, "run-tools", "how-to-extra.bat"), "rem");
		try {
			var fam = DownloadManager2Pack.DetectFamily(t);
			Assert.That(fam, Is.EqualTo(DownloadManager2PackFamily.Trellis2));
			var tert = DownloadManager2Pack.BuildTertiary(t, fam);
			Assert.That(tert.Exists(o => o.howToName != null && o.howToName.IndexOf("how-to-extra", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.True);
			Assert.That(tert.Exists(o => o.resolvedPath != null && o.resolvedPath.IndexOf("run-stableprojectorz.bat", System.StringComparison.OrdinalIgnoreCase) >= 0), Is.False);
		} finally {
			try { Directory.Delete(t, true); } catch { }
		}
	}

	[Test]
	public void DownloadsButton_NomadGated_AndRowProgressReportsHub(){
		string open = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_Open_UI.cs"));
		Assert.That(open, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(open, Does.Contain("RestoreBoundChromeUnder"));
		Assert.That(open, Does.Contain("ApplyBoundChromeCompactToolLabelTmp"));
		string row = File.ReadAllText(Gm("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs"));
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
