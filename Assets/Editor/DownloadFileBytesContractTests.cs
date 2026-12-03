using NUnit.Framework;
using spz;

/// <summary>
/// Backend per-file byte lines ("file: x/y MB (nn%)") must feed one combined overall fraction,
/// so a viewer never sees one file at 100% and the next at 0% with no overall figure.
/// </summary>
public sealed class DownloadFileBytesContractTests {

	[Test]
	public void ParsesFileNameAndByteCounts() {
		bool ok = DownloadManager2InstallSignals.TryParseFileBytes(
			"model.safetensors: 1.5/3.0 MB (50%)", out var file, out var done, out var total);
		Assert.That(ok, Is.True);
		Assert.That(file, Is.EqualTo("model.safetensors"));
		Assert.That(done, Is.EqualTo(1.5).Within(1e-9));
		Assert.That(total, Is.EqualTo(3.0).Within(1e-9));
	}

	[Test]
	public void LineWithoutByteCounts_IsRejected() {
		Assert.That(DownloadManager2InstallSignals.TryParseFileBytes(
			"Successfully installed torch", out _, out _, out _), Is.False);
	}

	[Test]
	public void ParsesGigabyteAndTqdmStyleCounts_AsMegabytes() {
		// Other generators print GB or tqdm-style "1.2G/2.3G"; both must land in the same MB units.
		bool ok = DownloadManager2InstallSignals.TryParseFileBytes(
			"unet.safetensors: 54%|#####| 1.2G/2.3G [00:10<00:08]", out var file, out var done, out var total);
		Assert.That(ok, Is.True);
		Assert.That(file, Is.EqualTo("unet.safetensors"));
		Assert.That(done, Is.EqualTo(1.2 * 1024).Within(0.01));
		Assert.That(total, Is.EqualTo(2.3 * 1024).Within(0.01));
	}

	[Test]
	public void BareFileCounts_AreNotBytes() {
		Assert.That(DownloadManager2InstallSignals.TryParseFileBytes(
			"Fetching 2/10 files", out _, out _, out _), Is.False);
		Assert.That(DownloadManager2InstallSignals.TryParseFileBytes(
			"processed 1/2 batches", out _, out _, out _), Is.False,
			"IgnoreCase unit B must not eat the b in batches");
	}

	[Test]
	public void ZeroTotal_IsRejected() {
		Assert.That(DownloadManager2InstallSignals.TryParseFileBytes(
			"a.bin: 0/0 MB", out _, out _, out _), Is.False);
	}

	[Test]
	public void CombinedFraction_WeightsByBytesNotByFileCount() {
		var job = new DownloadManager2Job();
		job.fileBytes["big.safetensors"] = new double[] { 900, 1000 };
		job.fileBytes["small.json"] = new double[] { 0, 100 };
		// 900 / 1100 = 0.818..., not the 0.5 a per-file average would give.
		Assert.That(job.FileBytesFraction(), Is.EqualTo(900f / 1100f).Within(1e-4f));
	}

	[Test]
	public void CombinedFraction_NeverReachesOne() {
		var job = new DownloadManager2Job();
		job.fileBytes["a.bin"] = new double[] { 100, 100 };
		Assert.That(job.FileBytesFraction(), Is.LessThan(1f));
	}

	[Test]
	public void CaptureMeter_WithoutColon_ParsesBytes() {
		// TRELLIS.2 install.py reporthook, from logs/install-capture/hub-session-b328.
		bool ok = DownloadManager2InstallSignals.TryParseFileBytes(
			"  0.5/1074.1 MB (45%)", out var file, out var done, out var total);
		Assert.That(ok, Is.True);
		Assert.That(file, Is.EqualTo("file"));
		Assert.That(done, Is.EqualTo(0.5).Within(1e-6));
		Assert.That(total, Is.EqualTo(1074.1).Within(1e-6));
		Assert.That(DownloadManager2InstallSignals.PercentFromMeterLine("  0.5/1074.1 MB (45%)"), Is.EqualTo(45));
	}

	[Test]
	public void CapturePipGbLine_ParsesAsMegabytes() {
		bool ok = DownloadManager2InstallSignals.TryParseFileBytes(
			"   ---------------------------------------- 3.5/3.5 GB 100.9 MB/s  0:00:33",
			out var file, out var done, out var total);
		Assert.That(ok, Is.True);
		Assert.That(file, Is.EqualTo("file"), "pip eta 0:00:33 is not a file name");
		Assert.That(done, Is.EqualTo(3.5 * 1024).Within(0.01));
		Assert.That(total, Is.EqualTo(3.5 * 1024).Within(0.01));
		Assert.That(DownloadManager2InstallSignals.PercentFromMeterLine(
			"   ---------------------------------------- 3.5/3.5 GB 100.9 MB/s  0:00:33"), Is.EqualTo(100));
	}

	[Test]
	public void CaptureBanner_NamesTheFollowingMeter() {
		Assert.That(DownloadManager2InstallSignals.TryParseDownloadBanner(
			"Downloading dinov3 from mirror 1/2: https://github.com/example/dinov3.zip", out var name), Is.True);
		Assert.That(name, Is.EqualTo("dinov3"));
		Assert.That(DownloadManager2InstallSignals.TryParseDownloadBanner(
			"Downloading torch-2.8.0%2Bcu128-cp311-cp311-win_amd64.whl (3461.4 MB)", out var whl), Is.True);
		Assert.That(whl, Does.StartWith("torch-"));
		Assert.That(DownloadManager2InstallSignals.TryParseDownloadBanner(
			"  Downloading pip-26.3-py3-none-any.whl.metadata (4.6 kB)", out _), Is.False);
		Assert.That(DownloadManager2InstallSignals.TryParseDownloadBanner(
			"Exception while Downloading hunyuan_model.safetensors", out _), Is.False);
	}

	[Test]
	public void ResolveFileKey_KeepsDistinctMeters() {
		string dinov3 = DownloadManager2InstallSignals.ResolveFileKey("file", "dinov3", 1074.1);
		string rmbg = DownloadManager2InstallSignals.ResolveFileKey("file", "RMBG-2.0", 784.8);
		Assert.That(dinov3, Is.EqualTo("dinov3"));
		Assert.That(rmbg, Is.EqualTo("RMBG-2.0"));
		Assert.That(dinov3, Is.Not.EqualTo(rmbg));
		string unnamed = DownloadManager2InstallSignals.ResolveFileKey("file", null, 1074.1);
		Assert.That(unnamed, Does.StartWith("bytes:"));
	}

	[Test]
	public void JobProgress_PrefersInstallerBytesOverZipComplete() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseInstalling;
		job.lastProgress = 1f;
		job.fileBytes["dinov3"] = new double[] { 537.05, 1074.1 };
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(537.05 / 1074.1).Within(1e-4));
	}

	[Test]
	public void WaitingForPing_DuringDownload_IsNotServerStartCard() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.lastProgress = 1f;
		job.fileBytes["dinov3"] = new double[] { 1074.1, 1074.1 };
		job.liveActivity = "Downloading… ~100%";
		job.cmdPid = 1;
		string status = DownloadManager2InstallSignals.UserFacingStatus(job);
		Assert.That(status, Does.Contain("Downloading…"));
		Assert.That(status, Does.Not.Contain("3D server"));
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.False);
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(job.FileBytesFraction()).Within(1e-4f));
	}

	[Test]
	public void WaitingForServer_SilentUvicornPortBound_UsesWaitUi() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.liveActivity = "Downloading… ~100%";
		job.fileBytes["dinov3"] = new double[] { 1074.1, 1074.1 };
		job.cmdPid = 1;
		DownloadManager2InstallSignals.NoteListenPortBound(job, true);
		Assert.That(job.sawServerStarting, Is.True);
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.True);
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(job), Does.Contain("3D server"));
		job.listenPortBusyAtLaunch = true;
		job.sawServerStarting = false;
		DownloadManager2InstallSignals.NoteListenPortBound(job, true);
		Assert.That(job.sawServerStarting, Is.False);
	}

	[Test]
	public void WaitingForServer_AfterUvicorn_UsesWaitUi() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.lastProgress = 1f;
		job.fileBytes["dinov3"] = new double[] { 1074.1, 1074.1 };
		job.liveActivity = "Downloading… ~100%";
		job.sawServerStarting = true;
		job.cmdPid = 1;
		string status = DownloadManager2InstallSignals.UserFacingStatus(job);
		Assert.That(status, Does.Contain("3D server"));
		Assert.That(status, Does.Not.Contain("Downloading…"));
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.True);
		float p = DownloadManager2Dock_UI.JobProgress01(job);
		Assert.That(p, Is.GreaterThan(0.1f));
		Assert.That(p, Is.LessThan(0.95f));
	}

	[Test]
	public void WaitingForServer_LoosePercentWithoutBytes_KeepsMeter() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.liveActivity = "Downloading… ~45%";
		job.cmdPid = 1;
		job.sawInstallerMeter = true;
		job.lastProgress = 0.45f;
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.False);
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0.45f).Within(1e-3f));
	}

	[Test]
	public void WaitingForServer_KeepsInFlightMeter() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.liveActivity = "Downloading… ~45%";
		job.cmdPid = 1;
		job.fileBytes["dinov3"] = new double[] { 483, 1074.1 };
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.False);
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(job), Does.Contain("45%"));
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(483f / 1074.1f).Within(1e-3f));
	}

	[Test]
	public void WaitingForPing_RunningOnCuda_IsNotServerStartCard() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.liveActivity = DownloadManager2InstallSignals.ActivityFromLine("Running on CUDA");
		if(string.IsNullOrEmpty(job.liveActivity)){ job.liveActivity = "Installing extra pieces…"; }
		job.cmdPid = 1;
		job.sawServerStarting = DownloadManager2InstallSignals.LooksLikeServerRunning("Running on CUDA");
		Assert.That(job.sawServerStarting, Is.False);
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.False);
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(job), Does.Not.Contain("3D server"));
	}

	[Test]
	public void WaitingForPing_InstallingExtra_IsNotServerStartCard() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseWaitingPing;
		job.liveActivity = "Installing extra pieces…";
		job.cmdPid = 1;
		job.lastProgress = 1f;
		job.fileBytes["dinov3"] = new double[] { 1074.1, 1074.1 };
		Assert.That(DownloadManager2InstallSignals.ShowListenWaitUi(job), Is.False);
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(job), Does.Contain("Installing extra"));
		Assert.That(DownloadManager2InstallSignals.UserFacingStatus(job), Does.Not.Contain("3D server"));
	}

	[Test]
	public void WaitPulse_MovesBetweenEnds() {
		float a = DownloadManager2Dock_UI.WaitPulse01(0f);
		float b = DownloadManager2Dock_UI.WaitPulse01(0.8f);
		Assert.That(a, Is.Not.EqualTo(b).Within(0.01f));
		Assert.That(a, Is.InRange(0.2f, 0.8f));
		Assert.That(b, Is.InRange(0.2f, 0.8f));
	}

	[Test]
	public void JobProgress_LaunchingDoesNotKeepZipComplete() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseLaunching;
		job.lastProgress = 1f;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0f));
	}

	[Test]
	public void JobProgress_ExtractingFillsBarEvenIfBytesRemain() {
		var job = new DownloadManager2Job();
		job.phase = "extracting";
		job.fileBytes["dinov3"] = new double[] { 1074.1, 1074.1 };
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(1f));
	}

	[Test]
	public void IncompleteRead_IsUsableFraction() {
		// Capture: HF connection drop mid-file, no live tqdm.
		bool ok = DownloadManager2InstallSignals.TryParseIncompleteRead(
			"Download failed (attempt 1/3): IncompleteRead(865828088 bytes read, 1718598832 more expected)",
			out var done, out var total);
		Assert.That(ok, Is.True);
		Assert.That(done, Is.GreaterThan(800));
		Assert.That(total, Is.GreaterThan(done));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"IncompleteRead(865828088 bytes read, 1718598832 more expected)"), Does.StartWith("Downloading… ~"));
	}

	[Test]
	public void StatedFileSize_FromPipBanner() {
		Assert.That(DownloadManager2InstallSignals.TryParseStatedFileSizeMB(
			"Downloading torch-2.8.0%2Bcu128-cp311-cp311-win_amd64.whl (3461.4 MB)", out var mb), Is.True);
		Assert.That(mb, Is.EqualTo(3461.4).Within(0.01));
		Assert.That(DownloadManager2InstallSignals.TryParseStatedFileSizeMB(
			"  Downloading pip-26.3-py3-none-any.whl.metadata (4.6 kB)", out _), Is.False);
	}

	[Test]
	public void HunyuanHfTqdm_AndTrellisGit_AreMeters() {
		Assert.That(DownloadManager2InstallSignals.TryParseFileBytes(
			"model.safetensors:  45%|████▌     | 450M/1.00G [00:10<00:12, 45.2MB/s]", out var file, out var done, out var total), Is.True);
		Assert.That(file, Is.EqualTo("model.safetensors"));
		Assert.That(done, Is.EqualTo(450).Within(0.01));
		Assert.That(total, Is.EqualTo(1024).Within(0.01));
		Assert.That(DownloadManager2InstallSignals.TryParseProgressPercent(
			"Receiving objects:  45% (450/1000)", out var gitPct), Is.True);
		Assert.That(gitPct, Is.EqualTo(45));
		Assert.That(DownloadManager2InstallSignals.TryParseProgressPercent(
			"Fetching 18 files:  22%|██▏       | 4/18 [00:12<00:45,  3.21s/it]", out var hfPct), Is.True);
		Assert.That(hfPct, Is.EqualTo(22));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Receiving objects:  45% (450/1000)"), Does.Contain("45%"));
		Assert.That(DownloadManager2InstallSignals.TryParseProgressPercent("Python 3.11", out _), Is.False);
		Assert.That(DownloadManager2InstallSignals.LineLooksLikeProgressMeter(
			"Receiving objects:  45% (450/1000)"), Is.True);
		Assert.That(DownloadManager2InstallSignals.LineLooksLikeProgressMeter(
			"  0.5/1074.1 MB (45%)"), Is.True);
	}

	[Test]
	public void DownloadBanner_HfEllipsisAndAnyPackArtifact() {
		Assert.That(DownloadManager2InstallSignals.TryParseDownloadBanner(
			"Downloading (…)lve/main/hunyuan_model.safetensors", out var hf), Is.True);
		Assert.That(hf, Does.Contain("hunyuan_model.safetensors"));
		Assert.That(DownloadManager2InstallSignals.TryParseExpectedTotalMB(
			"This will download about 6 GB of weights", out var about), Is.True);
		Assert.That(about, Is.EqualTo(6 * 1024).Within(0.01));
		Assert.That(DownloadManager2InstallSignals.TryParseExpectedTotalMB(
			"14 GB total on first run", out var total), Is.True);
		Assert.That(total, Is.EqualTo(14 * 1024).Within(0.01));
	}

	[Test]
	public void JobProgress_InstallingUsesLoosePercent_NotZipComplete() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseInstalling;
		job.lastProgress = 0.45f;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0f),
			"zip leftover / unset meter must not look like a 45% install");
		job.sawInstallerMeter = true;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0.45f).Within(1e-4f));
		job.lastProgress = 1f;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0.999f).Within(1e-4f));
		job.sawInstallerMeter = false;
		job.lastProgress = 1f;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0f));
	}

	[Test]
	public void Trellis1GradioPort_CountsAsServerStarting() {
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"Uvicorn running on http://127.0.0.1:7860"), Is.True);
	}
}
