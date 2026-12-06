using System.IO;

// NeuMatEx_REV T7 / R206 project context for the job API.
//
// Save and load code records the last .spz it touched. The compile job derives its project NeuMatEx/ folder
// from that path (sibling folder, same dir as the .spz). With no .spz the job stays session_only, and any
// project_neumatex_folder supplied over RPC is ignored. Nothing here writes to AppData or StreamingAssets.

namespace spz.NeuMatEx {

public static class NeuMatExProjectContext {
	static string lastSpzPath = string.Empty;
	static string lastBindManifestPath = string.Empty;

	public static string LastSpzPath => lastSpzPath;

	/// <summary>Path of the last bind-lock manifest written to a project NeuMatEx/ folder (empty if none).</summary>
	public static string LastBindManifestPath => lastBindManifestPath;

	public static void SetLastBindManifest(string path) {
		lastBindManifestPath = path ?? string.Empty;
	}

	public static void SetLastSpz(string spzPath) {
		lastSpzPath = spzPath ?? string.Empty;
		// t9 loop 21: a bind-lock manifest belongs to one project folder. Drop it when the project changes, so the
		// panel never reports a bind-lock that sits in another project's NeuMatEx/ folder.
		if (lastBindManifestPath.Length == 0) return;
		string folder = NeuMatExSessionPersist.ProjectFolderFor(lastSpzPath);
		bool sameProject = folder.Length > 0 &&
			lastBindManifestPath.StartsWith(folder + Path.DirectorySeparatorChar, System.StringComparison.OrdinalIgnoreCase);
		if (!sameProject) lastBindManifestPath = string.Empty;
	}

	public static void Clear() {
		lastSpzPath = string.Empty;
		lastBindManifestPath = string.Empty;
	}

	/// <summary>
	/// Replace the RPC-supplied project fields with the folder derived from the last .spz. Creates the sibling
	/// NeuMatEx/ folder when the .spz exists. No .spz on disk means session_only.
	/// </summary>
	public static NeuMatExSessionPersistJob ApplyTo(NeuMatExSessionPersistJob job, string spzPath) {
		if (job == null) return null;
		if (string.IsNullOrEmpty(spzPath) || !File.Exists(spzPath)) {
			job.ProjectOpen = false;
			job.ProjectNeuMatExFolder = string.Empty;
			return job;
		}
		string folder = NeuMatExSessionPersist.ProjectFolderFor(spzPath);
		if (string.IsNullOrEmpty(folder)) {
			job.ProjectOpen = false;
			job.ProjectNeuMatExFolder = string.Empty;
			return job;
		}
		Directory.CreateDirectory(folder);
		job.ProjectOpen = true;
		job.ProjectNeuMatExFolder = folder;
		return job;
	}
}
}
