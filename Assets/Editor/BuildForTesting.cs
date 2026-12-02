using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Builds Win64 player to Build_IL2CPP/StableProjectorz.exe for batch mode.
/// Invoked by build_for_testing.bat with -executeMethod BuildForTesting.BuildWin64
///
/// WebUI (forge-neo-swap R6 D1): Prefer true Forge Neo (Haoming02 neo branch) as the SD brain.
/// Official folder name: sd-webui-forge-neo. An existing checkout can be selected with SPZ_WEBUI_RUN_PATH.
/// Clean step preserves Neo + classic + legacy reForge folders under Build_IL2CPP.
///
/// Portable releases: scripts/package_portable_release.ps1 zips the player + classic Forge
/// (system Python + webui\venv; model weights stripped) + full Forge Neo (launch.py).
/// START_PORTABLE.bat / Finalize-SpzPortable.ps1 rewrite venv paths and junction Neo models.
/// </summary>
public static class BuildForTesting
{
	public const string RelativeOutputExe = "Build_IL2CPP/StableProjectorz.exe";
	/// <summary>Legacy classic Forge folder (discoverable fallback).</summary>
	public const string WebuiForgeFolderName = "stable-diffusion-webui-forge";
	/// <summary>True Forge Neo — preferred product WebUI (R6 D1).</summary>
	public const string WebuiForgeNeoFolderName = "sd-webui-forge-neo";
	/// <summary>Legacy reForge (not true Neo) — preserved on clean only.</summary>
	public const string WebuiReForgeLegacyFolderName = "stable-diffusion-webui-reForge";
	/// <summary>Preferred folder for clone/copy (true Neo first).</summary>
	public const string WebuiPreferredFolderName = WebuiForgeNeoFolderName;
	static readonly string[] WebuiPreserveFolderNames = {
		WebuiForgeNeoFolderName,
		WebuiForgeFolderName,
		WebuiReForgeLegacyFolderName,
	};
	const string WebuiNeoCloneUrl = "https://github.com/Haoming02/sd-webui-forge-classic.git";
	const string WebuiNeoCloneBranch = "neo";
	const string WebuiClassicCloneUrl = "https://github.com/lllyasviel/stable-diffusion-webui-forge.git";
	static readonly string[] BeeStateFilesRelative =
	{
		"Library/Bee/TundraBuildState.state",
		"Library/Bee/TundraBuildState.state.map",
		"Library/Bee/tundra.digestcache",
		"Library/Bee/tundra.digestcache.tmp",
	};

	/// <summary>
	/// Entry point for: Unity -batchmode -executeMethod BuildForTesting.BuildWin64 -quit
	/// </summary>
	/// <summary> Set to true to delete Build_IL2CPP before building (fixes "user-mapped section open" when the exe or another process has files locked). Close the built exe first. </summary>
	public static bool CleanBeforeBuild = false;

	[MenuItem("Build/Build Win64 for testing (IL2CPP)")]
	public static void BuildWin64() => BuildWin64Internal(false);

	[MenuItem("Build/Clean and Build Win64 (IL2CPP)")]
	public static void CleanAndBuildWin64() => BuildWin64Internal(cleanFirst: true);

	static void BuildWin64Internal(bool cleanFirst)
	{
		Debug.Log("[BuildForTesting] BuildWin64 started.");
		try
		{
			BuildWin64InternalCore(cleanFirst);
		}
		catch (System.Exception e)
		{
			Debug.LogError("[BuildForTesting] Exception: " + e.Message + "\n" + e.StackTrace);
			EditorApplication.Exit(1);
		}
	}

	static void BuildWin64InternalCore(bool cleanFirst)
	{
		// In batch mode, always clean first so that after closing the exe, the next build succeeds.
		if (Application.isBatchMode)
			cleanFirst = true;

		string projectRoot = Path.GetDirectoryName(Application.dataPath);
		string outputPath = Path.Combine(projectRoot, RelativeOutputExe.Replace('/', Path.DirectorySeparatorChar));
		string outputDir = Path.GetDirectoryName(outputPath);
		if ((CleanBeforeBuild || cleanFirst) && Directory.Exists(outputDir))
		{
			try
			{
				DeleteBuildOutputExceptForgeFolder(outputDir);
				Debug.Log("[BuildForTesting] Cleaned " + outputDir + " (preserved WebUI folders: " + string.Join(", ", WebuiPreserveFolderNames) + ").");
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("[BuildForTesting] Could not clean output folder (close StableProjectorz.exe and try again): " + e.Message);
			}
		}
		if (!Directory.Exists(outputDir))
			Directory.CreateDirectory(outputDir);
		TryPrepareBeeStateFilesForBatchBuild(projectRoot);

		var scenes = EditorBuildSettings.scenes;
		var enabledScenes = new System.Collections.Generic.List<string>();
		foreach (var s in scenes)
		{
			if (s.enabled)
				enabledScenes.Add(s.path);
		}
		if (enabledScenes.Count == 0)
		{
			Debug.LogError("[BuildForTesting] No enabled scenes in Build Settings.");
			EditorApplication.Exit(1);
			return;
		}

		BuildPlayerOptions opts = new BuildPlayerOptions
		{
			scenes = enabledScenes.ToArray(),
			locationPathName = outputPath,
			target = BuildTarget.StandaloneWindows64,
			options = BuildOptions.None
		};

		Debug.Log($"[BuildForTesting] Building to {outputPath} (scenes: {enabledScenes.Count})");
		BuildReport report = BuildPipeline.BuildPlayer(opts);
		BuildSummary summary = report.summary;

		if (summary.result == BuildResult.Succeeded)
		{
			Debug.Log($"[BuildForTesting] Build succeeded. Size: {summary.totalSize} bytes.");
			try
			{
				EnsureWebuiForgeInProjectRoot(projectRoot);
				CopyWebuiForgeFolderIntoBuild(projectRoot, outputDir);
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("[BuildForTesting] Post-build (Forge clone/copy) failed: " + e.Message);
			}
			EditorApplication.Exit(0);
		}
		else
		{
			string hint = "Check build_output.txt above. ";
			string summarized = report.SummarizeErrors();
			if (!string.IsNullOrEmpty(summarized))
				hint += "Errors: " + summarized + ". ";
			if (summarized != null && summarized.Contains("No space left on device"))
				hint += "Free disk space on the drive containing the project and Library, then run Build → Clean and Build Win64 (IL2CPP).";
			else if (summarized != null && summarized.Contains("user-mapped section open"))
				hint += "Close StableProjectorz.exe (and any copy), then run Build → Clean and Build Win64 (IL2CPP).";
			else if (summarized != null && (summarized.Contains("TundraBuildState.state") || summarized.Contains("tundra.digestcache")))
				hint += "Bee state file lock detected. Close Unity Editor/other build instances and antivirus scanners touching Library/Bee, then rerun Clean and Build.";
			else
				hint += "If you see 'user-mapped section open', close the exe and Clean+Build. If you see 'No space left on device', free disk space and Clean+Build.";
			Debug.LogError($"[BuildForTesting] Build failed: {summary.result}, errors: {summary.totalErrors}. {hint}");
			EditorApplication.Exit(1);
		}
	}

	/// <summary>
	/// Bee can fail with "Unable to rename state file" when stale/locked files exist in Library/Bee.
	/// Pre-clear known state files with retries so batch builds fail less often after interrupted runs.
	/// </summary>
	static void TryPrepareBeeStateFilesForBatchBuild(string projectRoot)
	{
		for (int i = 0; i < BeeStateFilesRelative.Length; i++)
		{
			string rel = BeeStateFilesRelative[i];
			string full = Path.Combine(projectRoot, rel.Replace('/', Path.DirectorySeparatorChar));
			TryDeleteFileWithRetry(full, rel, attempts: 8, sleepMs: 125);
		}
	}

	static void TryDeleteFileWithRetry(string fullPath, string relPath, int attempts, int sleepMs)
	{
		if (!File.Exists(fullPath))
			return;
		for (int i = 0; i < attempts; i++)
		{
			try
			{
				File.SetAttributes(fullPath, FileAttributes.Normal);
				File.Delete(fullPath);
				Debug.Log("[BuildForTesting] Cleared stale Bee state: " + relPath);
				return;
			}
			catch (System.Exception e)
			{
				bool isLast = i == attempts - 1;
				if (isLast)
				{
					Debug.LogWarning(
						"[BuildForTesting] Could not clear Bee state file '" + relPath + "'. " +
						"Another process may be locking Library/Bee. Close Unity Editor/other builds, then retry. " +
						"Error: " + e.Message);
				}
				else
				{
					Thread.Sleep(sleepMs);
				}
			}
		}
	}

	static bool FolderHasLaunchBat(string folder) {
		if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return false;
		return File.Exists(Path.Combine(folder, "run_noQuickEdit.bat"))
			|| File.Exists(Path.Combine(folder, "webui-user.bat"))
			|| File.Exists(Path.Combine(folder, "run.bat"))
			|| File.Exists(Path.Combine(folder, "webui.bat"));
	}

	/// <summary>Preferred install folder in project root: Neo if present with bat, else classic, else Neo path for clone target.</summary>
	static string ResolvePreferredWebuiSource(string projectRoot, out string folderName) {
		string neo = Path.Combine(projectRoot, WebuiForgeNeoFolderName);
		if (FolderHasLaunchBat(neo)) {
			folderName = WebuiForgeNeoFolderName;
			return neo;
		}
		string classic = Path.Combine(projectRoot, WebuiForgeFolderName);
		if (FolderHasLaunchBat(classic)) {
			folderName = WebuiForgeFolderName;
			return classic;
		}
		folderName = WebuiPreferredFolderName;
		return Path.Combine(projectRoot, WebuiPreferredFolderName);
	}

	/// <summary>If preferred Neo (or classic fallback) is missing a launch bat, clone Neo (R6 D1).</summary>
	static void EnsureWebuiForgeInProjectRoot(string projectRoot)
	{
		string preferred;
		string name;
		preferred = ResolvePreferredWebuiSource(projectRoot, out name);
		if (FolderHasLaunchBat(preferred))
			return;

		string gitPath = FindGitExe();
		if (string.IsNullOrEmpty(gitPath))
		{
			Debug.LogWarning("[BuildForTesting] Git not found. Install Git or run Build → Setup WebUI Forge Neo to clone " + WebuiPreferredFolderName + " into project root.");
			return;
		}

		string destFolder = Path.Combine(projectRoot, WebuiPreferredFolderName);
		if (Directory.Exists(destFolder) && !FolderHasLaunchBat(destFolder))
		{
			try { Directory.Delete(destFolder, true); }
			catch (System.Exception e) { Debug.LogWarning("[BuildForTesting] Could not remove incomplete Neo folder: " + e.Message); return; }
		}
		if (Directory.Exists(destFolder) && FolderHasLaunchBat(destFolder))
			return;

		Debug.Log("[BuildForTesting] Cloning " + WebuiPreferredFolderName + " (true Forge Neo R6 D1, branch neo) into project root...");
		try
		{
			var psi = new ProcessStartInfo
			{
				FileName = gitPath,
				Arguments = "clone --depth 1 --branch " + WebuiNeoCloneBranch + " \"" + WebuiNeoCloneUrl + "\" \"" + destFolder + "\"",
				WorkingDirectory = projectRoot,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true,
				CreateNoWindow = true
			};
			using (var p = Process.Start(psi))
			{
				if (p == null) { Debug.LogWarning("[BuildForTesting] Failed to start git."); return; }
				var stderr = new System.Text.StringBuilder();
				p.OutputDataReceived += (_, e) => { };
				p.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };
				p.BeginOutputReadLine();
				p.BeginErrorReadLine();
				if (!p.WaitForExit(300000))
				{
					try { p.Kill(); } catch { /* already gone */ }
					Debug.LogWarning("[BuildForTesting] git clone Neo timed out after 5 minutes.");
					return;
				}
				p.WaitForExit();
				if (p.ExitCode != 0)
				{
					Debug.LogWarning("[BuildForTesting] git clone Neo failed (exit " + p.ExitCode + "): " + stderr + " — classic URL " + WebuiClassicCloneUrl);
					return;
				}
			}
			Debug.Log("[BuildForTesting] Clone completed: " + destFolder);
		}
		catch (System.Exception e)
		{
			Debug.LogWarning("[BuildForTesting] Clone failed: " + e.Message);
		}
	}

	/// <summary>Delete all contents of the build output directory except WebUI candidate folders (classic Forge + reForge Neo) so venv/models/user data are never overwritten or deleted by the build.</summary>
	static void DeleteBuildOutputExceptForgeFolder(string outputDir)
	{
		if (!Directory.Exists(outputDir)) return;
		foreach (string path in Directory.GetFileSystemEntries(outputDir))
		{
			string name = Path.GetFileName(path);
			bool preserve = false;
			foreach (string keep in WebuiPreserveFolderNames)
			{
				if (string.Equals(name, keep, System.StringComparison.OrdinalIgnoreCase))
				{
					preserve = true;
					break;
				}
			}
			if (preserve)
			{
				continue;
			}
			try
			{
				if (Directory.Exists(path))
					Directory.Delete(path, true);
				else
					File.Delete(path);
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("[BuildForTesting] Could not delete " + path + ": " + e.Message);
			}
		}
	}

	static string FindGitExe()
	{
		string path = System.Environment.GetEnvironmentVariable("PATH");
		if (!string.IsNullOrEmpty(path))
		{
			foreach (string part in path.Split(';'))
			{
				string exe = Path.Combine(part.Trim(), "git.exe");
				if (File.Exists(exe)) return exe;
			}
		}
		foreach (string exe in new[] { @"C:\Program Files\Git\bin\git.exe", @"C:\Program Files (x86)\Git\bin\git.exe" })
			if (File.Exists(exe)) return exe;
		return null;
	}

	/// <summary>
	/// Copy preferred WebUI (Neo first) into build output. Classic Forge with venv/models is preserved
	/// beside it. If dest Neo is a stub (bat only, no launch.py), replace it with the full repo Neo tree
	/// and install neo-webui-user.bat so PYTHON/VENV_DIR point at sibling classic Forge.
	/// </summary>
	static void CopyWebuiForgeFolderIntoBuild(string projectRoot, string buildOutputDir)
	{
		string folderName;
		string sourceForge = ResolvePreferredWebuiSource(projectRoot, out folderName);
		string destForge = Path.Combine(buildOutputDir, folderName);
		if (!Directory.Exists(sourceForge) || !FolderHasLaunchBat(sourceForge))
		{
			Debug.LogWarning($"[BuildForTesting] Preferred WebUI '{folderName}' not found with launch bat in project root ({sourceForge}). Clone may have failed.");
			return;
		}
		string sourceBat = Path.Combine(sourceForge, "run_noQuickEdit.bat");
		if (!File.Exists(sourceBat))
			sourceBat = Path.Combine(sourceForge, "webui-user.bat");
		if (!File.Exists(sourceBat))
			sourceBat = Path.Combine(sourceForge, "run.bat");
		if (!File.Exists(sourceBat))
			sourceBat = Path.Combine(sourceForge, "webui.bat");
		if (!File.Exists(sourceBat))
			Debug.LogWarning($"[BuildForTesting] {folderName} exists but no run_noQuickEdit.bat / webui-user.bat / run.bat / webui.bat found.");
		try
		{
			bool isNeo = string.Equals(folderName, WebuiForgeNeoFolderName, System.StringComparison.OrdinalIgnoreCase);
			bool destHasLaunchPy = File.Exists(Path.Combine(destForge, "launch.py"));
			bool sourceHasLaunchPy = File.Exists(Path.Combine(sourceForge, "launch.py"));

			if (Directory.Exists(destForge))
			{
				// Stub Neo (bat only) must not block a full Neo tree from the repo checkout.
				if (isNeo && sourceHasLaunchPy && !destHasLaunchPy)
				{
					Debug.Log($"[BuildForTesting] Replacing stub Neo at {destForge} with full tree from {sourceForge}");
					Directory.Delete(destForge, true);
					FileUtil.CopyFileOrDirectory(sourceForge, destForge);
					InstallNeoUserBatWiredToClassic(projectRoot, buildOutputDir, destForge);
					Debug.Log($"[BuildForTesting] Copied full Neo → {destForge}");
					return;
				}
				if (File.Exists(sourceBat))
				{
					string destBat = Path.Combine(destForge, Path.GetFileName(sourceBat));
					File.Copy(sourceBat, destBat, overwrite: true);
					Debug.Log($"[BuildForTesting] Build WebUI folder already exists at {destForge}; updated launcher bat only (data/venv preserved).");
				}
				else
					Debug.Log($"[BuildForTesting] Build WebUI folder already exists at {destForge}; no bat to copy (data preserved).");
				if (isNeo && destHasLaunchPy)
					InstallNeoUserBatWiredToClassic(projectRoot, buildOutputDir, destForge);
				return;
			}
			FileUtil.CopyFileOrDirectory(sourceForge, destForge);
			Debug.Log($"[BuildForTesting] Copied {folderName} → {destForge}");
			if (isNeo)
				InstallNeoUserBatWiredToClassic(projectRoot, buildOutputDir, destForge);
		}
		catch (System.Exception e)
		{
			Debug.LogWarning("[BuildForTesting] Copy WebUI into build failed: " + e.Message);
		}
	}

	/// <summary>Point Neo webui-user.bat at sibling classic system Python + venv (installer/portable contract).</summary>
	static void InstallNeoUserBatWiredToClassic(string projectRoot, string buildOutputDir, string destNeo)
	{
		string template = Path.Combine(projectRoot, "installer", "postinstall", "neo-webui-user.bat");
		string destBat = Path.Combine(destNeo, "webui-user.bat");
		try
		{
			if (File.Exists(template))
			{
				File.Copy(template, destBat, overwrite: true);
				Debug.Log("[BuildForTesting] Installed Neo webui-user.bat wired to classic Forge python/venv.");
			}
		}
		catch (System.Exception e)
		{
			Debug.LogWarning("[BuildForTesting] Could not install Neo webui-user.bat: " + e.Message);
		}
	}
}
