using System.IO;
using NUnit.Framework;
using spz;

/// <summary>docs/specs/download-manager-2 Phase 1–2 contracts.</summary>
public sealed class DownloadManager2PhaseContractTests {

	static string Gm(params string[] parts) =>
		Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts));

	[Test]
	public void AbsoluteExtractPath_JoinsAppFolderNotProcessCwd(){
		string abs = DownloadManager2Paths.AbsoluteExtractPath("gen3d/trellis", @"F:\AppRoot");
		Assert.That(abs.Replace('\\', '/'), Does.Contain("AppRoot"));
		Assert.That(abs.Replace('\\', '/'), Does.Contain("gen3d/trellis").IgnoreCase);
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
		Assert.That(body, Does.Contain("return"));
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
		Assert.That(launchSrc, Does.Contain("cmd.exe /c"));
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
		Assert.That(launch, Does.Contain("cmd.exe /c"));
		Assert.That(launch, Does.Contain("<nul"));
		Assert.That(launch, Does.Not.Contain("environment.bat"));
		string dock = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("Log"));
		Assert.That(dock, Does.Contain("Pct"));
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
		string pack = File.ReadAllText(Gm("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Pack.cs"));
		Assert.That(pack, Does.Contain("DetectFamily"));
		Assert.That(pack, Does.Contain("Hunyuan21"));
		Assert.That(pack, Does.Contain("Trellis2"));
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
