// NeuMatEx_REV T12 / cmp-65 — real viewport texture probe.
// Reports a bind source only when a real Texture2D is registered. Never allocates a stand-in texture.
// Nothing in the repo produces a worker preview or base-color map yet, so both slots stay null in production.

using UnityEngine;

namespace spz.NeuMatEx {

public static class NeuMatExViewportTextureProbe {
	/// <summary>Worker-rendered preview. Set only by a real worker output. Null until one exists.</summary>
	public static Texture2D WorkerPreview;
	/// <summary>Mesh base-color map. Set only by a real base-color texture. Null until one exists.</summary>
	public static Texture2D BaseColor;

	/// <summary>True only for a live texture (Unity null after destroy counts as absent).</summary>
	public static bool HasWorkerPreview => WorkerPreview != null;
	public static bool HasBaseColor => BaseColor != null;

	public static void Clear() {
		WorkerPreview = null;
		BaseColor = null;
	}

	/// <summary>
	/// Picks the texture for on-mesh bind: worker preview first, then base color, else false.
	/// Never returns a null texture as success.
	/// </summary>
	public static bool TryPick(out Texture2D texture, out string mode) {
		if (HasWorkerPreview) {
			texture = WorkerPreview;
			mode = NeuMatExViewportBindPlan.ModeWorkerPreview;
			return true;
		}
		if (HasBaseColor) {
			texture = BaseColor;
			mode = NeuMatExViewportBindPlan.ModeBaseColor;
			return true;
		}
		texture = null;
		mode = NeuMatExViewportBindPlan.ModeNone;
		return false;
	}


	/// <summary>cmp-Q8: bind to the selected mesh renderers. No-op (0) without a real texture or a selection.</summary>
	public static int ApplyToSelected(System.Collections.Generic.IReadOnlyList<Renderer> selected) {
		// t9 fix (Q12): clear every earlier bind first, so a deselected or failed bind never keeps a stale texture.
		ClearBindings();
		if (selected == null || !TryPick(out _, out _)) return 0;
		int applied = 0;
		for (int i = 0; i < selected.Count; i++) {
			if (TryApplyToRenderer(selected[i])) applied++;
		}
		return applied;
	}


	static Texture MaterialTextureOrWhite(Renderer r, string key) {
		if (r.sharedMaterial != null) {
			Texture t = r.sharedMaterial.GetTexture(key);
			if (t != null) return t;
		}
		return Texture2D.whiteTexture;
	}

	static readonly System.Collections.Generic.List<Renderer> _bound = new System.Collections.Generic.List<Renderer>();

	/// <summary>Removes every property-block bind this probe made. Safe to call any time.</summary>
	public static void ClearBindings() {
		// t9 fix (Q12b): remove only our two texture keys. SetPropertyBlock(null) would also wipe the
		// mesh owner's values on the same renderer (SD_3D_Mesh sets _UniqueMeshID on its block).
		var block = new MaterialPropertyBlock();
		for (int i = 0; i < _bound.Count; i++) {
			Renderer r = _bound[i];
			if (r == null) continue;
			r.GetPropertyBlock(block);
			// Unity rejects null here, so put back what the material itself shows (white when it has none).
			block.SetTexture("_BaseMap", MaterialTextureOrWhite(r, "_BaseMap"));
			block.SetTexture("_MainTex", MaterialTextureOrWhite(r, "_MainTex"));
			r.SetPropertyBlock(block);
		}
		_bound.Clear();
	}

	/// <summary>
	/// On-mesh apply through a MaterialPropertyBlock, so the shared material is never mutated.
	/// Returns false and changes nothing when no real texture exists or the renderer is null.
	/// </summary>
	public static bool TryApplyToRenderer(Renderer renderer) {
		if (renderer == null) return false;
		if (!TryPick(out Texture2D tex, out _)) return false;
		var block = new MaterialPropertyBlock();
		renderer.GetPropertyBlock(block);
		block.SetTexture("_BaseMap", tex);
		block.SetTexture("_MainTex", tex);
		renderer.SetPropertyBlock(block);
		if (!_bound.Contains(renderer)) _bound.Add(renderer);
		return true;
	}
}

}
