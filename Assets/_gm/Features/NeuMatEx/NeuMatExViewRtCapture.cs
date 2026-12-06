using System;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T7 / R206 live view-RT observations.
//
// LMRM extract MUST sample enabled view-camera RTs (CamTextures), not the
// export_view_textures Save dialog. Disposable cam textures MUST be Destroyed.
// FastPath / camera mgr null, scenes-still-loading, and Save_MGR busy fail closed.
// Live MAX_NUM_VIEW_CAMERAS=6 MUST NOT be logged as paper 17+6.

namespace spz.NeuMatEx {

public sealed class NeuMatExViewRtCaptureJob {
	public string CaptureSource = NeuMatExViewRtCapture.SourceLiveViewRt;
	public bool FastPathReady = true;
	public bool CameraMgrPresent = true;
	public bool ScenesStillLoading;
	public bool SaveMgrBusy;
	public int EnabledViewCameraCount = NeuMatExViewRtCapture.LiveViewCap;
	public string ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive;
	public string Profile = "mvp";
	public bool AllocateDisposableCamTextures;
}

public sealed class NeuMatExViewRtCaptureResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public int ViewCount;
	public int AllocatedDisposableCamTextures;
	public int DestroyedDisposableCamTextures;
	public string CaptureSource = string.Empty;
}

public static class NeuMatExViewRtCapture {
	public const string SourceLiveViewRt = "live_view_rt";
	public const string SourceExportViewTextures = "export_view_textures";
	public const int LiveViewCap = 6;
	public const int PaperViewCount = 23;
	// Live view RT not 512² is resampled to the paper LMRM input; always labelled adaptation (R204/R206).
	public const string AdaptationResample512 = "adaptation:live_rt_resample_to_512";

	public static NeuMatExViewRtCaptureJob FromRpcParams(JObject p, string profile) {
		p = p ?? new JObject();
		int n = LiveViewCap;
		if (p["enabled_view_cameras"] != null && p["enabled_view_cameras"].Type != JTokenType.Null)
			n = (int)p["enabled_view_cameras"];
		return new NeuMatExViewRtCaptureJob {
			CaptureSource = ((string)p["capture_source"]) ?? SourceLiveViewRt,
			FastPathReady = p["fastpath_ready"] == null || p["fastpath_ready"].Type == JTokenType.Null
				? true
				: (bool)p["fastpath_ready"],
			CameraMgrPresent = p["camera_mgr_present"] == null || p["camera_mgr_present"].Type == JTokenType.Null
				? true
				: (bool)p["camera_mgr_present"],
			ScenesStillLoading = p["scenes_still_loading"] != null && (bool)p["scenes_still_loading"],
			SaveMgrBusy = p["save_mgr_busy"] != null && (bool)p["save_mgr_busy"],
			EnabledViewCameraCount = n,
			ViewPolicy = ((string)p["view_policy"]) ?? NeuMatExLmrmExtract.ViewPolicySixLive,
			Profile = string.IsNullOrEmpty(profile) ? "mvp" : profile,
			AllocateDisposableCamTextures = p["allocate_disposable_cam_textures"] != null &&
			                                (bool)p["allocate_disposable_cam_textures"]
		};
	}

	public static NeuMatExViewRtCaptureResult Run(NeuMatExViewRtCaptureJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (string.Equals(job.CaptureSource, SourceExportViewTextures, StringComparison.Ordinal))
			return Fail("observations MUST come from live view RTs, not export_view_textures (R206)");
		if (!string.Equals(job.CaptureSource, SourceLiveViewRt, StringComparison.Ordinal))
			return Fail("capture_source must be live_view_rt (R206)");
		if (!job.FastPathReady)
			return Fail("FastPath_API not ready (R206)");
		if (!job.CameraMgrPresent)
			return Fail("UserCameras_MGR null (R206)");
		if (job.ScenesStillLoading)
			return Fail("scenes still loading (R206)");
		if (job.SaveMgrBusy)
			return Fail("Save_MGR busy (R206)");
		if (job.EnabledViewCameraCount <= 0)
			return Fail("no enabled view cameras (R206)");
		if (job.EnabledViewCameraCount > LiveViewCap)
			return Fail("live view cameras cap at 6; MUST NOT silent-pad to 17+6 (R17/R206)");
		if (string.Equals(job.Profile, "paper", StringComparison.Ordinal) &&
		    (string.Equals(job.ViewPolicy, NeuMatExLmrmExtract.ViewPolicySixLive, StringComparison.Ordinal) ||
		     job.EnabledViewCameraCount < PaperViewCount))
			return Fail("paper extract with only 6 live views MUST refuse (R17/R202/R206)");

		// t9 loop 35: this capture allocates and destroys no cam textures. The flag is left to the caller, so both
		// counts stay zero here instead of reporting work that never happened.
		return new NeuMatExViewRtCaptureResult {
			Ok = true,
			Stage = "capture",
			ViewCount = job.EnabledViewCameraCount,
			AllocatedDisposableCamTextures = 0,
			DestroyedDisposableCamTextures = 0,
			CaptureSource = SourceLiveViewRt
		};
	}

	static NeuMatExViewRtCaptureResult Fail(string error) =>
		new NeuMatExViewRtCaptureResult { Ok = false, Error = error, Stage = "error" };
}

}
