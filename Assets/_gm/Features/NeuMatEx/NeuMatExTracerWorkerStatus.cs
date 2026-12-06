using System;

// NeuMatEx_REV T6 / R40 panel status for the tracer worker. States only: no file, refused, or shape accepted.
// "shape accepted" means the manifest is well formed. It is not a run and not a TTO success. TTO Success stays false.
// No state names a spp/steps preset as achieved, and no state claims bit-identity or path-trace output.

namespace spz.NeuMatEx {

public static class NeuMatExTracerWorkerStatus {
	public const string NoFile = "none (no file)";
	public const string ShapeAcceptedNote = "shape accepted; no tracer run; TTO success false";

	static string current = NoFile;

	public static string Current => current;

	public static void Reset() {
		current = NoFile;
	}

	/// <summary>Validate a tracer-worker manifest and record the panel state. Never records success.</summary>
	public static string Record(string json) {
		if (string.IsNullOrEmpty(json)) return current = NoFile;
		NeuMatExTracerWorkerLoadResult load = NeuMatExTracerWorkerLoader.Load(json);
		if (!load.Ok) return current = "refused: " + load.Error;
		return current = ShapeAcceptedNote;
	}
}
}
