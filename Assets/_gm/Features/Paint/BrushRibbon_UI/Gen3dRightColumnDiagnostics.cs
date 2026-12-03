using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Editor-only diagnostic: when the mode becomes dim_gen_3d, log every active CircleSlider
	/// and CanvasGroup in the right-hand ribbon column with its hierarchy path, alpha and
	/// interactability. Used to find which 2D control is still drawn over the 3D tools.
	/// Compiled out of player builds.
	/// </summary>
	public static class Gen3dRightColumnDiagnostics {

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		static void Hook() {
#if UNITY_EDITOR
			DimensionMode_MGR._Act_OnDimensionChanged -= OnDimensionChanged;
			DimensionMode_MGR._Act_OnDimensionChanged += OnDimensionChanged;
#endif
		}

#if UNITY_EDITOR
		static void OnDimensionChanged(DimensionMode mode) {
			if (mode != DimensionMode.dim_gen_3d) return;
			Dump();
		}

		[UnityEditor.MenuItem("SPZ/Diagnostics/Dump Right Column (Gen3D)")]
		static void DumpFromMenu() => Dump();

		static void Dump() {
			var sb = new StringBuilder();
			sb.AppendLine("[Gen3dRightColumnDiagnostics] Active 2D/3D controls in right column:");
			foreach (var slider in Object.FindObjectsByType<CircleSlider_Snapping_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
				if (slider == null || !slider.gameObject.activeInHierarchy) continue;
				sb.AppendLine($"  Circle: {PathOf(slider.transform)}  value={slider.value:0.##}");
			}
			foreach (var cg in Object.FindObjectsByType<CanvasGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
				if (cg == null || !cg.gameObject.activeInHierarchy || cg.alpha <= 0.01f) continue;
				if (!IsRightColumn(cg.transform)) continue;
				sb.AppendLine($"  CanvasGroup: {PathOf(cg.transform)}  alpha={cg.alpha:0.##} blocks={cg.blocksRaycasts}");
			}
			Debug.Log(sb.ToString());
		}

		static bool IsRightColumn(Transform t) {
			for (var p = t; p != null; p = p.parent) {
				if (p.name.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
			}
			return false;
		}

		static string PathOf(Transform t) {
			var sb = new StringBuilder(t.name);
			for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
			return sb.ToString();
		}
#endif
	}
}
