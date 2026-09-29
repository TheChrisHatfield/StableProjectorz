using System.Collections.Generic;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Optional per-request trace of resolved ControlNet wire fields (Forge Neo). Off by default; agents may enable.
	/// </summary>
	public static class ControlNetForgeTrace {
	    const string PrefsKey = "spz.controlnet.forge_trace.v1";

	    static List<Dictionary<string, object>> _units;
	    static List<Dictionary<string, object>> _lastSentAlways;

	    public static bool Enabled {
	        get => PlayerPrefs.GetInt(PrefsKey, 0) != 0;
	        set {
	            PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
	            PlayerPrefs.Save();
	        }
	    }

	    public static void ForceEnableForProbe() => Enabled = true;

	    public static void BeginRequest(){
	        _lastSentAlways = new List<Dictionary<string, object>>();
	        if (!Enabled) return;
	        _units = new List<Dictionary<string, object>>();
	    }

	    public static void RecordFromUnitArgs(int unitIndex, ControlNetUnit_NetworkArgs arg, string checkpointName){
	        if (arg == null) return;
	        var row = new Dictionary<string, object> {
	            { "unit", unitIndex },
	            { "model", arg.model ?? "" },
	            { "family", ControlNetForgeWire.ClassifyFamily(checkpointName, arg.model).ToString() },
	            { "module", arg.module ?? "" },
	            { "union_control_type", arg.union_control_type ?? "" },
	            { "type_filter", arg.type_filter ?? "" },
	        };
	        if (_lastSentAlways == null) _lastSentAlways = new List<Dictionary<string, object>>();
	        _lastSentAlways.Add(row);
	        if (!Enabled) return;
	        if (_units == null) _units = new List<Dictionary<string, object>>();
	        _units.Add(row);
	    }

	    /// <summary>Last generate request wire rows (always recorded).</summary>
	    public static object LastSentSnapshotOrNull(){
	        if (_lastSentAlways == null || _lastSentAlways.Count == 0) return null;
	        return new List<Dictionary<string, object>>(_lastSentAlways);
	    }

	    public static object SnapshotOrNull(){
	        if (!Enabled || _units == null || _units.Count == 0) return null;
	        return new List<Dictionary<string, object>>(_units);
	    }
	}
}
