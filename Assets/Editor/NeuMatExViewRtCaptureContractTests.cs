using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T7 / R206 live view-RT capture. Not export_view_textures. Not a train.
public sealed class NeuMatExViewRtCaptureContractTests {

	// t9 loop 35: Run allocates and destroys no cam textures, so the counts must be zero, not a claimed six.
	[Test]
	public void LiveViewRt_SixCams_Ok_ReportsNoTextureWork() {
		var job = new NeuMatExViewRtCaptureJob { AllocateDisposableCamTextures = true };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.ViewCount, Is.EqualTo(6));
		Assert.That(r.AllocatedDisposableCamTextures, Is.EqualTo(0));
		Assert.That(r.DestroyedDisposableCamTextures, Is.EqualTo(0));
		Assert.That(r.CaptureSource, Is.EqualTo(NeuMatExViewRtCapture.SourceLiveViewRt));
	}

	[Test]
	public void ExportViewTextures_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob {
			CaptureSource = NeuMatExViewRtCapture.SourceExportViewTextures
		};
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("export_view_textures"));
	}

	[Test]
	public void FastPathNotReady_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob { FastPathReady = false };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("FastPath"));
	}

	[Test]
	public void CameraMgrNull_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob { CameraMgrPresent = false };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("UserCameras_MGR"));
	}

	[Test]
	public void ScenesStillLoading_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob { ScenesStillLoading = true };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("scenes still loading"));
	}

	[Test]
	public void SaveMgrBusy_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob { SaveMgrBusy = true };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Save_MGR"));
	}

	[Test]
	public void PaperFromSixLive_FailsClosed() {
		var job = new NeuMatExViewRtCaptureJob {
			Profile = "paper",
			ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive,
			EnabledViewCameraCount = 6
		};
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("6 live"));
	}

	[Test]
	public void JobStart_Extract_ExportViewTextures_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["capture_source"] = NeuMatExViewRtCapture.SourceExportViewTextures
		};
		var req = new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 1,
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = extra
		};
		extra["kind"] = "extract";
		extra["profile"] = "mvp";
		JObject env = api.Process(req);
		Assert.That((bool)env["result"]["success"], Is.True);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("export_view_textures"));
	}
}
