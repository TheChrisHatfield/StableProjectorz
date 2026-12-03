using System.IO;
using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// pip index resolve from capture 20261127-035219: ~4 min/line on requirements-lock,
/// NGC getaddrinfo retries, wheel-list burst, "~14GB total" is the models step.
/// </summary>
public sealed class DownloadPipIndexContractTests {

	[Test]
	public void LockLine_ParsesRequirementsLock() {
		Assert.That(DownloadManager2InstallSignals.TryParseRequirementsLockLine(
			"Collecting absl-py==2.3.1 (from -r F:\\pack\\code\\requirements-lock.txt (line 9))",
			out int n), Is.True);
		Assert.That(n, Is.EqualTo(9));
	}

	[Test]
	public void Collecting_KeepsPackageName_ThroughNgcRetry() {
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Collecting accelerate==1.12.0 (from -r code\\requirements-lock.txt (line 10))"),
			Is.EqualTo("Installing accelerate…"));
		Assert.That(DownloadManager2InstallSignals.LooksLikePipIndexRetry(
			"WARNING: Retrying (Retry(total=4, connect=None, read=None, redirect=None, status=None)) after connection broken by 'NameResolutionError(\"HTTPSConnection(host='pypi.ngc.nvidia.com', port=443): Failed to resolve 'pypi.ngc.nvidia.com' ([Errno 11001] getaddrinfo failed)\")': /accelerate/"),
			Is.True);
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"WARNING: Retrying (Retry(total=0, connect=None, read=None, redirect=None, status=None)) after connection broken by 'NewConnectionError': /pip/"),
			Is.Null,
			"index retry must not replace Collecting on the card");
	}

	[Test]
	public void InstallingCollected_IsUnpack_UntilSuccessfullyInstalled() {
		var job = new DownloadManager2Job();
		job.fileBytes["Downloading torch-2.8.0%2Bcu128-cp311-cp311-win_amd64.whl"] = new double[] { 0, 3461.4 };
		job.fileBytes["Downloading torchvision-0.23.0%2Bcu128-cp311-cp311-win_amd64.whl"] = new double[] { 0, 7.5 };
		DownloadManager2InstallSignals.NotePipUnpacking(job);
		Assert.That(job.pipUnpacking, Is.True);
		Assert.That(job.fileBytes["Downloading torch-2.8.0%2Bcu128-cp311-cp311-win_amd64.whl"][0],
			Is.EqualTo(0).Within(0.01), "collected starts unpack; meters may already be 100% but collected itself must not complete");
		DownloadManager2InstallSignals.CompleteInstalledPackages(job,
			"Successfully installed torch-2.8.0+cu128 torchaudio-2.8.0+cu128 torchvision-0.23.0+cu128");
		Assert.That(job.fileBytes["Downloading torch-2.8.0%2Bcu128-cp311-cp311-win_amd64.whl"][0],
			Is.EqualTo(3461.4).Within(0.01));
		Assert.That(job.fileBytes["Downloading torchvision-0.23.0%2Bcu128-cp311-cp311-win_amd64.whl"][0],
			Is.EqualTo(7.5).Within(0.01));
		Assert.That(job.pipUnpacking, Is.False);
		Assert.That(DownloadManager2InstallSignals.HasIncompleteFileBytes(job), Is.False);
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Installing collected packages: torchaudio, torchvision, torch"),
			Is.EqualTo("Unpacking packages…"));
	}

	[Test]
	public void WheelListBurst_IsNotEightyActiveDownloads() {
		var job = new DownloadManager2Job();
		float t = 100f;
		job.pendingFileLabel = "a.whl";
		Assert.That(DownloadManager2InstallSignals.NotePipWheelBanner(job, t), Is.False);
		job.pendingFileLabel = "b.whl";
		Assert.That(DownloadManager2InstallSignals.NotePipWheelBanner(job, t + 0.05f), Is.False);
		job.fileBytes["a.whl"] = new double[] { 0, 4.7 };
		job.fileBytes["b.whl"] = new double[] { 0, 38.9 };
		job.pendingFileLabel = "c.whl";
		Assert.That(DownloadManager2InstallSignals.NotePipWheelBanner(job, t + 0.1f), Is.True);
		Assert.That(job.fileBytes["a.whl"][0], Is.EqualTo(4.7).Within(0.01));
		Assert.That(job.fileBytes["b.whl"][0], Is.EqualTo(38.9).Within(0.01));
	}

	[Test]
	public void TorchSizedBanner_IsNotAListing() {
		var job = new DownloadManager2Job();
		Assert.That(DownloadManager2InstallSignals.NotePipWheelBanner(job, 1f), Is.False);
	}

	[Test]
	public void ModelsPrior_ClearsPipBytes_SoFourteenGigIsNotGrandTotal() {
		var job = new DownloadManager2Job();
		job.fileBytes["torch"] = new double[] { 3461.4, 3461.4 };
		job.pipLockLine = 80;
		job.pipLockTotal = 90;
		DownloadManager2InstallSignals.BeginModelsStep(job, 14 * 1024);
		Assert.That(job.fileBytes.Count, Is.EqualTo(1));
		Assert.That(job.fileBytes[DownloadManager2InstallSignals.ModelsFileKey][0], Is.EqualTo(0).Within(0.01));
		Assert.That(job.fileBytes[DownloadManager2InstallSignals.ModelsFileKey][1],
			Is.EqualTo(14 * 1024).Within(0.01));
		Assert.That(job.pipLockLine, Is.EqualTo(0));
		Assert.That(job.expectedTotalMB, Is.EqualTo(14 * 1024).Within(0.01));
		Assert.That(job.modelsStepPrior, Is.True);
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"This may take 10-30 minutes on first install (~14GB total). Please wait"),
			Is.EqualTo("Downloading models…"));
	}

	[Test]
	public void JobProgress_UsesLockLine_NotCompletedTorch() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseInstalling;
		job.fileBytes["torch"] = new double[] { 3461.4, 3461.4 };
		job.pipLockLine = 10;
		job.pipLockTotal = 90;
		Assert.That(DownloadManager2InstallSignals.HasIncompleteFileBytes(job), Is.False);
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(10f / 90f).Within(1e-4f));
	}

	[Test]
	public void PipLockEta_InterpolatesFromCaptureCadence() {
		var job = new DownloadManager2Job();
		DownloadManager2InstallSignals.NotePipLockLine(job, 9, 0f);
		job.pipLockTotal = 90;
		Assert.That(DownloadManager2InstallSignals.TryPipLockSecondsLeft(job, 10f, out _), Is.False);
		Assert.That(DownloadManager2InstallSignals.TryPipLockSecondsLeft(job, 60f, out double early), Is.True);
		Assert.That(early, Is.EqualTo(81 * DownloadManager2InstallSignals.PipLockSecondsPerLine).Within(1.0));
		DownloadManager2InstallSignals.NotePipLockLine(job, 10, 248f);
		Assert.That(DownloadManager2InstallSignals.TryPipLockSecondsLeft(job, 248f, out double measured), Is.True);
		Assert.That(measured, Is.EqualTo(80 * 248.0).Within(1.0));
	}

	[Test]
	public void LookingInIndexes_DoesNotClobberCollecting() {
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Looking in indexes: https://pypi.org/simple, https://pypi.ngc.nvidia.com"),
			Is.Null);
	}

	[Test]
	public void HfWeightName_IsTheLiveDownload() {
		Assert.That(DownloadManager2InstallSignals.TryParseHfWeightName(
			"  sparse_structure_decoder  (microsoft/TRELLIS-image-large/ckpts/ss_dec_conv3d_16l8_fp16)",
			out var name), Is.True);
		Assert.That(name, Is.EqualTo("sparse_structure_decoder"));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"  tex_slat_flow_model_1024  (ckpts/slat_flow_imgshape2tex_dit_1_3B_1024_bf16)"),
			Is.EqualTo("Downloading tex_slat_flow_model_1024…"));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Xet Storage is enabled for this repo, but the 'hf_xet' package is not installed. Falling back to regular HTTP download."),
			Is.Null);
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("  Retrying in 5 seconds..."),
			Is.EqualTo("Download dropped, retrying…"));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("  TRELLIS.2 model weights ready."),
			Is.EqualTo("Models ready."));
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine("[INIT] Loading Trellis 2 pipeline, please wait..."),
			Is.EqualTo("Loading the 3D model…"));
		Assert.That(DownloadManager2InstallSignals.LooksLikeServerStarting(
			"Trellis2-StableProjectorz API Server is starting up:"), Is.True);
	}

	[Test]
	public void PipMeter_UsesEtaWord_NotElapsedAtHundredPercent() {
		Assert.That(DownloadManager2InstallSignals.TryParseMeterSpeedMBps(
			"   ---------------------------------------- 3.5/3.5 GB 102.7 MB/s  0:00:34", out var mbps), Is.True);
		Assert.That(mbps, Is.EqualTo(102.7).Within(0.05));
		Assert.That(DownloadManager2InstallSignals.TryParseMeterEtaSeconds(
			"   ---------------------------------------- 3.5/3.5 GB 102.7 MB/s  0:00:34", out _), Is.False,
			"bare 0:00:34 at 100% is elapsed, not remaining");
		Assert.That(DownloadManager2InstallSignals.TryParseMeterEtaSeconds(
			"   ---------------------------------------- 2.0/2.0 MB 18.0 MB/s eta 0:00:00", out float eta0), Is.True);
		Assert.That(eta0, Is.EqualTo(0f));
		var job = new DownloadManager2Job();
		job.fileBytes["torch"] = new double[] { 1000, 3461.4 };
		job.pipMeterMBps = 102.7;
		Assert.That(DownloadManager2InstallSignals.TryPipMeterSecondsLeft(job, out double left), Is.True);
		Assert.That(left, Is.EqualTo((3461.4 - 1000) / 102.7).Within(0.5));
		job.pipUnpacking = true;
		Assert.That(DownloadManager2InstallSignals.TryPipMeterSecondsLeft(job, out _), Is.False);
		job.fileBytes["torch"] = new double[] { 3461.4, 3461.4 };
		job.phase = DownloadManager2InstallSignals.PhaseInstalling;
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.LessThan(0.98f));
	}

	[Test]
	public void RequirementAlreadySatisfied_DoesNotClobberCard() {
		Assert.That(DownloadManager2InstallSignals.ActivityFromLine(
			"Requirement already satisfied: pip==26.3 in F:\\pack\\code\\venv\\Lib\\site-packages"),
			Is.Null);
	}

	[Test]
	public void ModelsFolderGrowth_IsTheHfByteMeter() {
		var job = new DownloadManager2Job();
		job.phase = DownloadManager2InstallSignals.PhaseInstalling;
		DownloadManager2InstallSignals.BeginModelsStep(job, 14 * 1024);
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job), Is.EqualTo(0f).Within(1e-4f));
		Assert.That(DownloadManager2InstallSignals.NoteModelsObservedMB(job, 13 * 1024), Is.True);
		Assert.That(job.fileBytes.Count, Is.EqualTo(1), "folder growth must not add a second file");
		Assert.That(DownloadManager2Dock_UI.JobProgress01(job),
			Is.EqualTo(13f / 14f).Within(1e-3f));
		Assert.That(DownloadManager2InstallSignals.NoteModelsObservedMB(job, 500), Is.False,
			"a smaller IncompleteRead must not rewind the folder meter");
		DownloadManager2InstallSignals.CompleteModelsStep(job);
		Assert.That(job.fileBytes[DownloadManager2InstallSignals.ModelsFileKey][0],
			Is.EqualTo(14 * 1024).Within(0.01));
		Assert.That(DownloadManager2InstallSignals.LooksLikeModelsReady(
			"  TRELLIS.2 model weights ready."), Is.True);
	}

	[Test]
	public void ModelsDirBytes_CountsOnlyFilesUnderModels() {
		string pack = Path.Combine(Path.GetTempPath(), "spz-models-" + Path.GetRandomFileName());
		string models = DownloadManager2ModelCache.ModelsDir(pack);
		Directory.CreateDirectory(models);
		File.WriteAllBytes(Path.Combine(models, "w.bin"), new byte[2048]);
		try {
			Assert.That(DownloadManager2ModelCache.DirectoryBytesOrZero(models), Is.EqualTo(2048));
			Assert.That(DownloadManager2ModelCache.DirectoryBytesOrZero(
				Path.Combine(pack, "missing")), Is.EqualTo(0));
		} finally {
			Directory.Delete(pack, true);
		}
	}

	[Test]
	public void CountLockEntries_SkipsComments() {
		string dir = Path.Combine(Path.GetTempPath(), "spz-lock-" + Path.GetRandomFileName());
		Directory.CreateDirectory(Path.Combine(dir, "code"));
		File.WriteAllText(Path.Combine(dir, "code", "requirements-lock.txt"),
			"# comment\r\n\r\nabsl-py==2.3.1\r\naccelerate==1.12.0\r\n");
		try {
			Assert.That(DownloadManager2InstallSignals.CountRequirementsLockEntries(dir), Is.EqualTo(2));
		} finally {
			Directory.Delete(dir, true);
		}
	}
}
