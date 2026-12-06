using System;
using System.IO;
using System.Text.RegularExpressions;

// NeuMatEx_REV T7 / R206 — observations go to project files, never inlined as base64 JSON.
// Paths are <project>/NeuMatEx/obs/obs_<jobId>_v<NN>_<channel>.png. Inline payloads above the 10 MB socket cap fail closed (R202).

namespace spz.NeuMatEx {

public static class NeuMatExObsPaths {
	public const string FolderName = "obs";
	public const int MaxViewIndexExclusive = 23;
	public const long MaxInlineJsonBytes = 10L * 1024L * 1024L;

	// Job ids are Guid "D" strings (hex + dashes). No separators or dots, so no path traversal.
	static readonly Regex JobIdPattern = new Regex("^[A-Za-z0-9-]{1,64}\\z", RegexOptions.CultureInvariant);
	static readonly string[] Channels = { "rgb", "depth", "normals" };

	public static string ObsFolder(string projectNeuMatExFolder) {
		if (string.IsNullOrEmpty(projectNeuMatExFolder)) return null;
		return Path.Combine(projectNeuMatExFolder, FolderName);
	}

	/// <summary>File name for one observation, or null when any input is unsafe (path traversal, bad channel, view out of range).</summary>
	public static string ObsFileName(string jobId, int viewIndex, string channel) {
		if (string.IsNullOrEmpty(jobId) || !JobIdPattern.IsMatch(jobId)) return null;
		if (viewIndex < 0 || viewIndex >= MaxViewIndexExclusive) return null;
		if (Array.IndexOf(Channels, channel) < 0) return null;
		return "obs_" + jobId + "_v" + viewIndex.ToString("D2") + "_" + channel + ".png";
	}

	/// <summary>Full file path for one observation, or null if the name is unsafe.</summary>
	public static string ObsFilePath(string projectNeuMatExFolder, string jobId, int viewIndex, string channel) {
		string folder = ObsFolder(projectNeuMatExFolder);
		string name = ObsFileName(jobId, viewIndex, channel);
		if (folder == null || name == null) return null;
		return Path.Combine(folder, name);
	}

	/// <summary>True only when an inline payload fits under the socket cap. Six 2K RGBA frames as base64 do not fit.</summary>
	public static bool InlinePayloadFits(long bytes) {
		return bytes >= 0 && bytes <= MaxInlineJsonBytes;
	}
}

}
