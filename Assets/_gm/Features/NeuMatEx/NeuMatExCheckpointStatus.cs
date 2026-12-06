using System;

namespace spz.NeuMatEx {

// NeuMatEx_REV T8 / T5 panel status for a local checkpoint folder. States only: none, refused, or files present.
// "files present" means the probe verified listed files. It is not an encode and never sets InferComplete.
public static class NeuMatExCheckpointStatus {
	public const string NoFile = "none (no folder)";
	public const string FilesPresentNote = "files present; no encode run; InferComplete false";

	static string current = NoFile;

	// Loop 4 fix: the project the current state was recorded for. A state recorded for one .spz must not
	// be shown for another project, so the panel reads it only through CurrentFor.
	static string recordedFor;

	public static string Current => current;

	/// <summary>The checkpoint state for this project only. Another project (or none) shows NoFile.</summary>
	public static string CurrentFor(string spzPath) {
		if (string.IsNullOrEmpty(spzPath) || !string.Equals(recordedFor, spzPath, StringComparison.Ordinal))
			return NoFile;
		return current;
	}

	public static void Reset() {
		current = NoFile;
		recordedFor = null;
	}

	public static string Record(string folder) {
		if (string.IsNullOrEmpty(folder)) return current = NoFile;
		return RecordResult(NeuMatExCheckpointProbe.Probe(folder));
	}

	/// <summary>Record an already-computed probe result, so a job does not hash the weights twice.</summary>
	public static string RecordResult(NeuMatExCheckpointProbeResult r) {
		recordedFor = NeuMatExProjectContext.LastSpzPath ?? string.Empty;
		if (r == null) return current = NoFile;
		if (!r.Ok) return current = "refused: " + r.Error;
		return current = FilesPresentNote;
	}
}
}
