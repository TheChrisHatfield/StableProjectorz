using System;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T7 / R206 / US4 — bind compiled package without clobbering paint.
//
// Bind is additive / material-slot. MUST NOT fire OnLayerStackStructureChanged
// (PaintUndo_MGR clears history on that event). MUST NOT rewrite layer Content,
// stack count, or paint resolution. Viewport MAY show base color until R23 HLSL.
// MUST NOT write a silent AppData dump.

namespace spz.NeuMatEx {

public sealed class NeuMatExPaintStackSnapshot {
	public int LayerCount;
	public string ContentSample = string.Empty;
	public int UndoDepth;
	public bool VisibleCompositeApplies = true;
	public int PaintWidth;
	public int PaintHeight;
	public int PaintSlices = 1;
}

public sealed class NeuMatExPaintBindJob {
	public NeuMatExPaintStackSnapshot Before;
	public bool FireStructureChangedOnBind;
	public bool ClearLayerContent;
	public bool SkipCompositeOntoAccumulation;
	public bool ChangePaintResolution;
	public bool WriteSilentAppDataDump;
	public string PackageJson = "{}";
}

public sealed class NeuMatExPaintBindResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public NeuMatExPaintStackSnapshot After;
	public bool BoundToMaterialSlot;
	public bool StructureChangedFired;
	public bool UndoCleared;
}

public static class NeuMatExPaintBind {
	public static NeuMatExPaintBindJob FromRpcParams(JObject p) {
		p = p ?? new JObject();
		JObject snap = p["paint_stack"] as JObject ?? new JObject();
		return new NeuMatExPaintBindJob {
			Before = new NeuMatExPaintStackSnapshot {
				LayerCount = snap["layer_count"] != null ? (int)snap["layer_count"] : 0,
				ContentSample = ((string)snap["content_sample"]) ?? string.Empty,
				UndoDepth = snap["undo_depth"] != null ? (int)snap["undo_depth"] : 0,
				VisibleCompositeApplies = snap["composite"] == null || (bool)snap["composite"],
				PaintWidth = snap["w"] != null ? (int)snap["w"] : 0,
				PaintHeight = snap["h"] != null ? (int)snap["h"] : 0,
				PaintSlices = snap["slices"] != null ? (int)snap["slices"] : 1
			},
			FireStructureChangedOnBind = p["fire_structure_changed"] != null && (bool)p["fire_structure_changed"],
			ClearLayerContent = p["clear_layer_content"] != null && (bool)p["clear_layer_content"],
			SkipCompositeOntoAccumulation = p["skip_composite"] != null && (bool)p["skip_composite"],
			ChangePaintResolution = p["change_paint_resolution"] != null && (bool)p["change_paint_resolution"],
			WriteSilentAppDataDump = p["write_appdata_backup"] != null && (bool)p["write_appdata_backup"],
			PackageJson = ((string)p["package_json"]) ?? "{}"
		};
	}

	public static NeuMatExPaintBindResult Run(NeuMatExPaintBindJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (job.Before == null)
			return Fail("paint snapshot required before bind (R206)");
		if (job.WriteSilentAppDataDump)
			return Fail("MUST NOT write a silent AppData dump (R202/R206)");
		if (job.FireStructureChangedOnBind)
			return Fail("bind MUST NOT fire OnLayerStackStructureChanged (R206)");
		if (job.ClearLayerContent)
			return Fail("bind MUST NOT clear layer Content (R50/R206)");
		if (job.SkipCompositeOntoAccumulation && job.Before.LayerCount >= 1)
			return Fail("bind MUST keep layer composite onto accumulation when a stack exists (R206)");
		if (job.ChangePaintResolution)
			return Fail("neural bake MUST NOT change paint resolution (R49/R206)");

		var after = Copy(job.Before);
		if (after.LayerCount != job.Before.LayerCount)
			return Fail("layer count changed (R50)");
		if (!string.Equals(after.ContentSample, job.Before.ContentSample, StringComparison.Ordinal))
			return Fail("layer Content sample changed (R50/R206)");
		if (after.UndoDepth != job.Before.UndoDepth)
			return Fail("PaintUndo_MGR history MUST survive bind (R206)");
		if (after.PaintWidth != job.Before.PaintWidth || after.PaintHeight != job.Before.PaintHeight ||
		    after.PaintSlices != job.Before.PaintSlices)
			return Fail("paint resolution changed (R49)");

		// Loop 20 fix: this only validates the caller's declared snapshot. No material slot is bound here, so it must
		// not report a bind. The stage and flag say so, and the job's bind-only result carries the same stage.
		return new NeuMatExPaintBindResult {
			Ok = true,
			Stage = "snapshot_validated_no_bind",
			After = after,
			BoundToMaterialSlot = false,
			StructureChangedFired = false,
			UndoCleared = false
		};
	}

	static NeuMatExPaintBindResult Fail(string error) {
		return new NeuMatExPaintBindResult { Ok = false, Error = error, Stage = "error" };
	}

	static NeuMatExPaintStackSnapshot Copy(NeuMatExPaintStackSnapshot s) {
		return new NeuMatExPaintStackSnapshot {
			LayerCount = s.LayerCount,
			ContentSample = s.ContentSample ?? string.Empty,
			UndoDepth = s.UndoDepth,
			VisibleCompositeApplies = s.VisibleCompositeApplies,
			PaintWidth = s.PaintWidth,
			PaintHeight = s.PaintHeight,
			PaintSlices = s.PaintSlices
		};
	}
}

}
