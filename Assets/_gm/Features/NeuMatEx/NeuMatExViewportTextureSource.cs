// NeuMatEx_REV T12 / Q9 — producers for the viewport probe. Only real textures are bound:
//   - worker preview: an existing NeuMatEx/worker_preview.png beside the last .spz (decoded from disk).
//   - base color: an existing main texture on a selected renderer's material (not copied, not owned).
// Never creates a stand-in texture. Missing or unreadable input fails closed (slot cleared).

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace spz.NeuMatEx {

public static class NeuMatExViewportTextureSource {
	public const string WorkerPreviewFileName = "worker_preview.png";

	// Only the texture decoded from disk is owned here; selection textures belong to the scene.
	static Texture2D _ownedWorkerPreview;

	/// <summary>
	/// Decodes NeuMatEx/worker_preview.png beside the last .spz into the probe. Returns the state.
	/// Missing file clears the slot; unreadable bytes refuse and clear the slot.
	/// </summary>
	public static string LoadWorkerPreviewBeside(string spzPath) {
		ReleaseOwnedWorkerPreview();
		if (string.IsNullOrEmpty(spzPath)) return "none (no project)";
		string dir = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(dir)) return "none (no project)";
		string file = Path.Combine(dir, "NeuMatEx", WorkerPreviewFileName);
		if (!File.Exists(file)) return "none (no file)";
		byte[] bytes;
		try { bytes = File.ReadAllBytes(file); }
		catch (Exception e) { return "refused: read failed (" + e.GetType().Name + ")"; }
		var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
		if (!ImageConversion.LoadImage(tex, bytes)) {
			UnityEngine.Object.DestroyImmediate(tex);
			return "refused: not a readable image";
		}
		_ownedWorkerPreview = tex;
		NeuMatExViewportTextureProbe.WorkerPreview = tex;
		return "loaded from file (not a neural path-trace claim)";
	}

	/// <summary>
	/// Binds the first selected renderer's existing main texture as base color. Returns true only when one exists.
	/// The texture is not copied and not destroyed here.
	/// </summary>
	public static bool BindBaseColorFromSelection(IReadOnlyList<Renderer> selected) {
		// t9 fix (Q12): a call with no real texture must not keep an earlier base color.
		NeuMatExViewportTextureProbe.BaseColor = null;
		if (selected == null) return false;
		for (int i = 0; i < selected.Count; i++) {
			Renderer r = selected[i];
			if (r == null || r.sharedMaterial == null) continue;
			if (r.sharedMaterial.mainTexture is Texture2D tex && tex != null) {
				NeuMatExViewportTextureProbe.BaseColor = tex;
				return true;
			}
		}
		return false;
	}

	static void ReleaseOwnedWorkerPreview() {
		// t9 fix (Q12): drop property-block refs to the texture before it is destroyed.
		NeuMatExViewportTextureProbe.ClearBindings();
		if (_ownedWorkerPreview != null) UnityEngine.Object.DestroyImmediate(_ownedWorkerPreview);
		_ownedWorkerPreview = null;
		NeuMatExViewportTextureProbe.WorkerPreview = null;
	}
}

}
