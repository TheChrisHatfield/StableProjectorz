using UnityEngine.Profiling;

// NeuMatEx_REV T9 Unity Profiler probe for NeuMatExVramSample (R8 / R60 / R102).
//
// Reads Profiler.GetAllocatedMemoryForGraphicsDriver(): bytes the Unity process has allocated for the graphics
// driver. That is per-process, not device-wide VRAM (Unity + driver + one AI resident), so DeviceWide is false.
// The sample is recorded for diagnostics but never sets PeakMeasured. Bytes only; no GB literals.

namespace spz.NeuMatEx {

public sealed class NeuMatExVramProbeUnityProfiler : INeuMatExVramProbe {
	public string Name => "unity_profiler";
	public bool DeviceWide => false;

	public bool TryReadUsedBytes(out long usedBytes, out string error) {
		usedBytes = 0;
		try {
			usedBytes = Profiler.GetAllocatedMemoryForGraphicsDriver();
			error = null;
			return true;
		} catch (System.Exception e) {
			error = "unity profiler read failed: " + e.Message;
			return false;
		}
	}
}
}
