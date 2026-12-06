using System;
using System.Collections.Generic;

// NeuMatEx_REV T9 device-wide VRAM sampler contract (R8, R60, R102, R105).
//
// Peak is measured only from a device-wide probe that actually returned a sample (nvml / DXGI / profiler).
// The shipped probe is an UNWIRED stub: it never reports a value, so PeakMeasured stays false.
// Nothing here converts weight size, policy cap, or paper figures into a peak. Bytes only, no GB literals.

namespace spz.NeuMatEx {

public interface INeuMatExVramProbe {
	/// <summary>Source label written into the result, e.g. "nvml", "dxgi", "unity_profiler".</summary>
	string Name { get; }
	/// <summary>True only for a device-wide reading (Unity + driver + AI residents). Per-process or driver-only readings are false.</summary>
	bool DeviceWide { get; }
	bool TryReadUsedBytes(out long usedBytes, out string error);
}

public sealed class NeuMatExVramSampleResult {
	public bool PeakMeasured;
	/// <summary>Null when unmeasured. Never a policy cap or a weight size.</summary>
	public long? PeakBytes;
	public string PeakStatus = NeuMatExDeviceGate.PeakStatusUnmeasured;
	public string Source = string.Empty;
	public int SampleCount;
	public int NonDeviceWideCount;
	public string[] Errors = Array.Empty<string>();
}

/// <summary>Probe that is not wired to any device API yet. Always reports no sample.</summary>
public sealed class NeuMatExVramProbeUnwired : INeuMatExVramProbe {
	public string Name => "unwired";
	public bool DeviceWide => true;
	public bool TryReadUsedBytes(out long usedBytes, out string error) {
		usedBytes = 0;
		error = "no nvml / DXGI / profiler sample source wired (T9 open)";
		return false;
	}
}

public static class NeuMatExVramSample {
	public static INeuMatExVramProbe[] DefaultProbes() => new INeuMatExVramProbe[] { new NeuMatExVramProbeUnwired() };

	public static NeuMatExVramSampleResult Sample(IEnumerable<INeuMatExVramProbe> probes) {
		var r = new NeuMatExVramSampleResult();
		var errors = new List<string>();
		long peak = 0;
		if (probes != null) {
			foreach (INeuMatExVramProbe probe in probes) {
				if (probe == null) continue;
				if (!probe.TryReadUsedBytes(out long used, out string err)) {
					errors.Add(probe.Name + ": " + (err ?? "no sample"));
					continue;
				}
				if (used < 0) {
					errors.Add(probe.Name + ": negative byte count rejected");
					continue;
				}
				if (!probe.DeviceWide) {
					r.NonDeviceWideCount++;
					errors.Add(probe.Name + ": not device-wide; not used for T9 peak");
					continue;
				}
				r.SampleCount++;
				if (r.SampleCount == 1 || used > peak) {
					peak = used;
					r.Source = probe.Name;
				}
			}
		}
		r.Errors = errors.ToArray();
		if (r.SampleCount > 0) {
			r.PeakMeasured = true;
			r.PeakBytes = peak;
			r.PeakStatus = "measured";
		} else {
			r.PeakMeasured = false;
			r.PeakBytes = null;
			r.PeakStatus = NeuMatExDeviceGate.PeakStatusUnmeasured;
		}
		return r;
	}
}
}
