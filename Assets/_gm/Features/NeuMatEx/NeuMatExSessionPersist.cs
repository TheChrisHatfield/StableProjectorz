using System;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T7 / R206 project persist policy.
//
// Until Save_MGR copies NeuMatEx/ with the .spz, packages are session-only.
// MUST NOT silent-dump to AppData or StreamingAssets. Busy save/load fail closed.

namespace spz.NeuMatEx {

public sealed class NeuMatExSessionPersistJob {
	public bool ProjectOpen;
	public string ProjectNeuMatExFolder = string.Empty;
	public bool SaveMgrBusy;
	public bool LoadMgrBusy;
	public bool WriteAppDataBackup;
	public bool WriteStreamingAssetsBackup;
	public string PackageJson = "{}";
	public string MeshFileName = "mesh";
	public string DecoderIdSha256 = string.Empty;
}

public sealed class NeuMatExSessionPersistResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public string PersistMode = string.Empty;
	public string WrittenPath = string.Empty;
}

public static class NeuMatExSessionPersist {
	public const string ModeSessionOnly = "session_only";
	public const string ModeProjectNeuMatEx = "project_neumatex_folder";

	public static NeuMatExSessionPersistJob FromRpcParams(JObject p) {
		p = p ?? new JObject();
		return new NeuMatExSessionPersistJob {
			ProjectOpen = p["project_open"] != null && (bool)p["project_open"],
			ProjectNeuMatExFolder = ((string)p["project_neumatex_folder"]) ?? string.Empty,
			SaveMgrBusy = p["save_mgr_busy"] != null && (bool)p["save_mgr_busy"],
			LoadMgrBusy = p["load_mgr_busy"] != null && (bool)p["load_mgr_busy"],
			WriteAppDataBackup = p["write_appdata_backup"] != null && (bool)p["write_appdata_backup"],
			WriteStreamingAssetsBackup = p["write_streamingassets_backup"] != null &&
			                             (bool)p["write_streamingassets_backup"],
			PackageJson = ((string)p["package_json"]) ?? "{}",
			MeshFileName = ((string)p["mesh_file"]) ?? "mesh",
			DecoderIdSha256 = ((string)p["decoder_id"]) ?? string.Empty
		};
	}

	public static NeuMatExSessionPersistResult Run(NeuMatExSessionPersistJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (job.SaveMgrBusy)
			return Fail("Save_MGR busy (R206)");
		if (job.LoadMgrBusy)
			return Fail("Save_MGR loading (R206)");
		if (job.WriteAppDataBackup)
			return Fail("MUST NOT write a silent AppData dump (R202/R206)");
		if (job.WriteStreamingAssetsBackup)
			return Fail("MUST NOT write packages into StreamingAssets (R202/R206)");

		if (!job.ProjectOpen || string.IsNullOrEmpty(job.ProjectNeuMatExFolder)) {
			return new NeuMatExSessionPersistResult {
				Ok = true,
				Stage = "rpc_result_only",
				PersistMode = ModeSessionOnly,
				WrittenPath = string.Empty
			};
		}

		if (!Directory.Exists(job.ProjectNeuMatExFolder))
			return Fail("project NeuMatEx/ folder missing; bind after load MUST fail if JSON is gone (R206)");

		// t9 loop 19: decoder_id becomes part of the filename, so it must be a real sha256 content id first.
		if (!string.IsNullOrEmpty(job.DecoderIdSha256)) {
			try {
				NeuMatExDecoderGuard.RequireSha256ContentId(job.DecoderIdSha256);
			} catch (ArgumentException e) {
				return Fail("decoder_id refused: " + e.Message);
			}
		}
		string name = SanitizeMeshFile(job.MeshFileName);
		string hash8 = Hash8(job.DecoderIdSha256);
		if (string.IsNullOrEmpty(hash8))
			return Fail("decoder_id hash8 required for {mesh_file}_{hash8}.json (R202)");
		string fileName = name + "_" + hash8 + ".json";
		if (fileName.IndexOf(':') >= 0)
			return Fail("filename MUST NOT contain ':' from sha256: prefix (R202)");
		// cmp-31 / R59: the extract registry is saved beside the package. If it fails, the package is not written.
		NeuMatExExtractRegistryPersistResult reg = NeuMatExExtractRegistryPersist.Save(job.ProjectNeuMatExFolder);
		if (!reg.Ok)
			return Fail("extract registry save failed: " + reg.Error);
		string path = Path.Combine(job.ProjectNeuMatExFolder, fileName);
		File.WriteAllText(path, job.PackageJson ?? "{}");
		return new NeuMatExSessionPersistResult {
			Ok = true,
			Stage = "wrote_project_neumatex",
			PersistMode = ModeProjectNeuMatEx,
			WrittenPath = path
		};
	}

	/// <summary>Sibling folder next to the .spz that holds the project's NeuMatEx/ packages and registry.</summary>
	public const string ProjectFolderName = "NeuMatEx";

	public static string ProjectFolderFor(string spzPath) {
		if (string.IsNullOrEmpty(spzPath)) return string.Empty;
		string dir = Path.GetDirectoryName(spzPath);
		return string.IsNullOrEmpty(dir) ? string.Empty : Path.Combine(dir, ProjectFolderName);
	}

	/// <summary>
	/// cmp-32: called from Save_MGR after a project load. Restores the extract registry from the project NeuMatEx/
	/// folder. A project with no NeuMatEx/ folder is session-only, not an error. Save_MGR busy fails closed.
	/// </summary>
	public static NeuMatExSessionPersistResult BindFolderAfterLoad(string projectNeuMatExFolder, bool saveMgrBusy) {
		if (saveMgrBusy)
			return Fail("Save_MGR busy (R206)");
		// t9 loop 37 / both: a project load replaces the in-process registry. Fingerprints from the previous project
		// must not carry over; the project's own registry (if any) is loaded below.
		NeuMatExExtractRegistry.ClearAll();
		if (string.IsNullOrEmpty(projectNeuMatExFolder) || !Directory.Exists(projectNeuMatExFolder)) {
			return new NeuMatExSessionPersistResult {
				Ok = true,
				Stage = "session_only_no_project_folder",
				PersistMode = ModeSessionOnly,
				WrittenPath = string.Empty
			};
		}
		NeuMatExExtractRegistryPersistResult reg = NeuMatExExtractRegistryPersist.Load(projectNeuMatExFolder);
		if (!reg.Ok)
			return Fail("extract registry load failed: " + reg.Error);
		return new NeuMatExSessionPersistResult {
			Ok = true,
			Stage = "loaded_project_neumatex",
			PersistMode = ModeProjectNeuMatEx,
			WrittenPath = projectNeuMatExFolder
		};
	}

	/// <summary>
	/// cmp-33 / R206: copy the source project's NeuMatEx/ folder next to the saved .spz. Missing source is
	/// session_only (Ok, nothing copied). Same folder is a no-op. Busy Save_MGR fails before any copy.
	/// Copies files and subfolders only into the project folder; never AppData or StreamingAssets.
	/// </summary>
	public static NeuMatExSessionPersistResult CopyFolderForSave(string sourceSpzPath, string destSpzPath, bool saveMgrBusy) {
		if (saveMgrBusy)
			return Fail("Save_MGR busy (R206)");
		if (string.IsNullOrEmpty(destSpzPath))
			return Fail("no destination .spz for NeuMatEx/ copy (R206)");
		string src = ProjectFolderFor(sourceSpzPath);
		string dst = ProjectFolderFor(destSpzPath);
		if (string.IsNullOrEmpty(src) || !Directory.Exists(src)) {
			return new NeuMatExSessionPersistResult {
				Ok = true,
				Stage = "session_only_no_source_folder",
				PersistMode = ModeSessionOnly,
				WrittenPath = string.Empty
			};
		}
		if (string.Equals(Path.GetFullPath(src), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase)) {
			return new NeuMatExSessionPersistResult {
				Ok = true,
				Stage = "same_folder_no_copy",
				PersistMode = ModeProjectNeuMatEx,
				WrittenPath = dst
			};
		}
		try {
			CopyDirectory(src, dst);
		} catch (IOException e) {
			return Fail("NeuMatEx/ copy failed: " + e.Message);
		} catch (UnauthorizedAccessException e) {
			return Fail("NeuMatEx/ copy denied: " + e.Message);
		}
		return new NeuMatExSessionPersistResult {
			Ok = true,
			Stage = "copied_project_neumatex",
			PersistMode = ModeProjectNeuMatEx,
			WrittenPath = dst
		};
	}

	static void CopyDirectory(string src, string dst) {
		Directory.CreateDirectory(dst);
		foreach (string file in Directory.GetFiles(src)) {
			File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
		}
		foreach (string sub in Directory.GetDirectories(src)) {
			CopyDirectory(sub, Path.Combine(dst, Path.GetFileName(sub)));
		}
	}

	/// <summary>
	/// cmp-36 / R206: write one manifest JSON into the project NeuMatEx/ folder. Same guards as Run: busy and
	/// AppData/StreamingAssets refuse; no project means session_only (nothing written). Manifest only, never G-buffers.
	/// </summary>
	public static NeuMatExSessionPersistResult WriteManifest(NeuMatExSessionPersistJob job, string fileName, string json) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (job.SaveMgrBusy) return Fail("Save_MGR busy (R206)");
		if (job.LoadMgrBusy) return Fail("Save_MGR loading (R206)");
		if (job.WriteAppDataBackup) return Fail("MUST NOT write a silent AppData dump (R202/R206)");
		if (job.WriteStreamingAssetsBackup) return Fail("MUST NOT write packages into StreamingAssets (R202/R206)");
		if (!job.ProjectOpen || string.IsNullOrEmpty(job.ProjectNeuMatExFolder)) {
			return new NeuMatExSessionPersistResult {
				Ok = true,
				Stage = "rpc_result_only",
				PersistMode = ModeSessionOnly,
				WrittenPath = string.Empty
			};
		}
		if (!Directory.Exists(job.ProjectNeuMatExFolder))
			return Fail("project NeuMatEx/ folder missing (R206)");
		string safe = SanitizeMeshFile(fileName);
		if (string.IsNullOrEmpty(safe) || safe.IndexOf(':') >= 0)
			return Fail("manifest file name invalid (R206)");
		string path = Path.Combine(job.ProjectNeuMatExFolder, safe);
		File.WriteAllText(path, json ?? "{}");
		NeuMatExProjectContext.SetLastBindManifest(path);
		return new NeuMatExSessionPersistResult {
			Ok = true,
			Stage = "wrote_bind_manifest",
			PersistMode = ModeProjectNeuMatEx,
			WrittenPath = path
		};
	}

	public static NeuMatExSessionPersistResult BindAfterLoad(string path, bool loadMgrBusy = false) {
		if (loadMgrBusy)
			return Fail("Save_MGR loading (R206)");
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
			return Fail("session-only package gone after load; bind MUST fail (R206)");
		// cmp-31 / R59: restore the extract registry from the same project NeuMatEx/ folder.
		NeuMatExExtractRegistryPersistResult reg = NeuMatExExtractRegistryPersist.Load(Path.GetDirectoryName(path));
		if (!reg.Ok)
			return Fail("extract registry load failed: " + reg.Error);
		return new NeuMatExSessionPersistResult {
			Ok = true,
			Stage = "loaded_project_neumatex",
			PersistMode = ModeProjectNeuMatEx,
			WrittenPath = path
		};
	}

	static string SanitizeMeshFile(string meshFile) {
		if (string.IsNullOrEmpty(meshFile))
			return "mesh";
		var chars = meshFile.ToCharArray();
		for (int i = 0; i < chars.Length; i++) {
			char c = chars[i];
			bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ||
			          c == '.' || c == '_' || c == '-';
			if (!ok) chars[i] = '_';
		}
		return new string(chars);
	}

	static string Hash8(string decoderId) {
		if (string.IsNullOrEmpty(decoderId))
			return string.Empty;
		string hex = decoderId;
		const string prefix = "sha256:";
		if (hex.StartsWith(prefix, StringComparison.Ordinal))
			hex = hex.Substring(prefix.Length);
		if (hex.Length < 8)
			return string.Empty;
		return hex.Substring(0, 8);
	}

	static NeuMatExSessionPersistResult Fail(string error) {
		return new NeuMatExSessionPersistResult { Ok = false, Error = error, Stage = "error" };
	}
}

}
