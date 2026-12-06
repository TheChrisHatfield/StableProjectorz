using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// NeuMatEx_REV cmp-53 (live pixel dump, host only): render each enabled view camera into its own disposable RT,
// then write them to NeuMatEx/obs as PNG files. Fail closed.
//
// Refused, with nothing written: no project, view count outside 1..6, UserCameras_MGR null (EditMode), orbit capture
// hiding extra views (extract must not render fewer views), fewer enabled view cameras than requested (no pad), a
// null or uncreated RT, or a render exception. Never copies the viewport composite. Files are PNG on disk, never inline payloads.
// export_view_textures stays refused by NeuMatExViewRtCapture. Disposable RTs are destroyed after the write.

namespace spz.NeuMatEx {

public static class NeuMatExObsWriter {
	public const int Cap = NeuMatExViewRtCapture.LiveViewCap;
	// Paper LMRM input is 512; a live view RT at this size needs no resample on the host.
	public const int RenderSize = 512;

	/// <summary>Render each of the first `count` enabled view cameras into its own disposable RT.</summary>
	public static bool TryGetLiveViewRts(int count, out RenderTexture[] rts, out string error) {
		rts = null;
		error = string.Empty;
		if (count <= 0 || count > Cap) {
			error = "view count must be 1 to " + Cap + "; no silent pad (R17/R206)";
			return false;
		}
		UserCameras_MGR mgr = UserCameras_MGR.instance;
		if (mgr == null) {
			error = "UserCameras_MGR null (no live scene or EditMode); nothing rendered (fail closed)";
			return false;
		}
		if (UserCameras_MGR.OrbitCaptureHidesExtraViews) {
			error = "orbit capture is hiding extra views; extract refuses rather than render fewer views (fail closed)";
			return false;
		}

		var cams = new List<View_UserCamera>(count);
		int total = mgr.GetViewCameraCount();
		for (int i = 0; i < total && cams.Count < count; i++) {
			View_UserCamera c = mgr.GetViewCamera(i);
			if (c != null && c.gameObject.activeSelf) cams.Add(c);
		}
		if (cams.Count < count) {
			error = "need " + count + " enabled view cameras, found " + cams.Count + " (no pad; fail closed)";
			return false;
		}

		var made = new RenderTexture[count];
		try {
			for (int i = 0; i < count; i++) {
				var rt = new RenderTexture(RenderSize, RenderSize, 24, RenderTextureFormat.ARGB32);
				if (!rt.Create()) {
					rt.Release();
					UnityEngine.Object.Destroy(rt);
					throw new InvalidOperationException("disposable RT " + i + " failed to create");
				}
				made[i] = rt;
				cams[i].RenderImmediate(rt, false, CameraClearFlags.SolidColor, true, false, null);
			}
		} catch (Exception e) {
			DestroyAll(made);
			error = "live view render failed (fail closed): " + e.Message;
			return false;
		}
		rts = made;
		return true;
	}

	/// <summary>JobApi entry point. Project folder comes from the last .spz, never from RPC (cmp-34).</summary>
	public static bool TryDumpForJob(string spzPath, string jobId, int viewCount, out string error) {
		error = string.Empty;
		string folder = NeuMatExSessionPersist.ProjectFolderFor(spzPath ?? string.Empty);
		if (string.IsNullOrEmpty(folder)) {
			error = "no project .spz; observations not written (fail closed)";
			return false;
		}
		if (!TryGetLiveViewRts(viewCount, out RenderTexture[] rts, out error)) return false;
		try {
			return TryWriteAll(folder, jobId, rts, out error);
		} finally {
			DestroyAll(rts);
		}
	}

	/// <summary>Check every RT first, then write. Any refusal leaves the folder untouched.</summary>
	public static bool TryWriteAll(string projectNeuMatExFolder, string jobId, RenderTexture[] rts, out string error) {
		error = string.Empty;
		if (rts == null || rts.Length == 0 || rts.Length > Cap) {
			error = "need 1 to " + Cap + " live view RTs (fail closed)";
			return false;
		}
		for (int i = 0; i < rts.Length; i++) {
			if (rts[i] == null || !rts[i].IsCreated()) {
				error = "view " + i + " RT is null or not created; no observation files written (fail closed)";
				return false;
			}
		}
		var paths = new string[rts.Length];
		for (int i = 0; i < rts.Length; i++) {
			paths[i] = NeuMatExObsPaths.ObsFilePath(projectNeuMatExFolder, jobId, i, "rgb");
			if (paths[i] == null) {
				error = "unsafe observation path rejected (R206)";
				return false;
			}
		}
		Directory.CreateDirectory(NeuMatExObsPaths.ObsFolder(projectNeuMatExFolder));
		for (int i = 0; i < rts.Length; i++) {
			File.WriteAllBytes(paths[i], ReadPng(rts[i]));
		}
		return true;
	}

	static void DestroyAll(RenderTexture[] rts) {
		if (rts == null) return;
		for (int i = 0; i < rts.Length; i++) {
			if (rts[i] == null) continue;
			rts[i].Release();
			UnityEngine.Object.Destroy(rts[i]);
			rts[i] = null;
		}
	}

	// Main thread only: reads the active RT into a temporary Texture2D and encodes PNG bytes.
	static byte[] ReadPng(RenderTexture rt) {
		RenderTexture previous = RenderTexture.active;
		var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
		try {
			RenderTexture.active = rt;
			tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
			tex.Apply(false);
			return tex.EncodeToPNG();
		} finally {
			RenderTexture.active = previous;
			UnityEngine.Object.Destroy(tex);
		}
	}
}
}
