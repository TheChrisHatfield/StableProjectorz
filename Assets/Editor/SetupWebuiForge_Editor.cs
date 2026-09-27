using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor menus to clone WebUI into project root (forge-neo-swap R6 D1: true Forge Neo preferred).
/// </summary>
public static class SetupWebuiForge_Editor
{
	const string WebuiNeoFolderName = "sd-webui-forge-neo";
	const string WebuiClassicFolderName = "stable-diffusion-webui-forge";
	const string NeoCloneUrl = "https://github.com/Haoming02/sd-webui-forge-classic.git";
	const string NeoCloneBranch = "neo";
	const string ClassicCloneUrl = "https://github.com/lllyasviel/stable-diffusion-webui-forge.git";

	[MenuItem("Build/Setup WebUI Forge Neo (clone to project root)")]
	public static void CloneWebuiNeoToProjectRoot()
	{
		CloneIntoProjectRoot(WebuiNeoFolderName, NeoCloneUrl, "WebUI Forge Neo", NeoCloneBranch);
	}

	[MenuItem("Build/Setup WebUI Forge classic (clone to project root)")]
	public static void CloneWebuiForgeToProjectRoot()
	{
		CloneIntoProjectRoot(WebuiClassicFolderName, ClassicCloneUrl, "WebUI Forge (classic)", null);
	}

	static void CloneIntoProjectRoot(string folderName, string cloneUrl, string label, string branch)
	{
		string projectRoot = Path.GetDirectoryName(Application.dataPath);
		string destFolder = Path.Combine(projectRoot, folderName);
		if (Directory.Exists(destFolder))
		{
			var files = Directory.GetFiles(destFolder);
			var dirs = Directory.GetDirectories(destFolder);
			if (files.Length > 0 || dirs.Length > 0)
			{
				bool overwrite = EditorUtility.DisplayDialog(label + " folder exists",
					$"'{folderName}' already exists in project root. Open folder?",
					"Open folder", "Cancel");
				if (overwrite)
					EditorUtility.RevealInFinder(destFolder);
				return;
			}
		}

		string gitPath = FindGitExe();
		if (string.IsNullOrEmpty(gitPath))
		{
			EditorUtility.DisplayDialog("Git not found",
				"Git was not found. Clone manually:\n" +
				"git clone " + (string.IsNullOrEmpty(branch) ? "" : ("--branch " + branch + " ")) + cloneUrl + " " + folderName,
				"OK");
			return;
		}

		string branchNote = string.IsNullOrEmpty(branch) ? "" : ("\nBranch: " + branch);
		bool run = EditorUtility.DisplayDialog("Clone " + label,
			"Clone into project root?\n\nPath: " + destFolder + "\nURL: " + cloneUrl + branchNote +
			"\n\nIf a checkout already exists elsewhere, point SPZ_WEBUI_RUN_PATH at its webui-user.bat instead of cloning again.",
			"Clone", "Cancel");
		if (!run) return;

		if (Directory.Exists(destFolder))
		{
			try { Directory.Delete(destFolder, true); }
			catch (System.Exception e)
			{
				EditorUtility.DisplayDialog("Error", "Could not remove existing folder: " + e.Message, "OK");
				return;
			}
		}

		string args = string.IsNullOrEmpty(branch)
			? "clone --depth 1 \"" + cloneUrl + "\" \"" + destFolder + "\""
			: "clone --depth 1 --branch " + branch + " \"" + cloneUrl + "\" \"" + destFolder + "\"";
		ProcessStartInfo psi = new ProcessStartInfo
		{
			FileName = gitPath,
			Arguments = args,
			WorkingDirectory = projectRoot,
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		UnityEngine.Debug.Log("[SetupWebuiForge] Running: " + psi.FileName + " " + psi.Arguments);
		try
		{
			using (var p = Process.Start(psi))
			{
				if (p == null)
				{
					EditorUtility.DisplayDialog("Error", "Failed to start git.", "OK");
					return;
				}
				// Read both streams as they arrive. ReadToEnd on one side first deadlocks
				// once git fills the other pipe.
				var stderr = new System.Text.StringBuilder();
				var stdout = new System.Text.StringBuilder();
				p.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.AppendLine(e.Data); };
				p.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.AppendLine(e.Data); };
				p.BeginOutputReadLine();
				p.BeginErrorReadLine();
				if (!p.WaitForExit(600000))
				{
					try { p.Kill(); } catch { /* already gone */ }
					EditorUtility.DisplayDialog("Clone failed", "git clone timed out after 10 minutes.", "OK");
					return;
				}
				p.WaitForExit();
				if (p.ExitCode != 0)
				{
					EditorUtility.DisplayDialog("Clone failed", stderr.ToString(), "OK");
					return;
				}
			}
			EditorUtility.DisplayDialog("Done", label + " cloned to:\n" + destFolder, "OK");
			EditorUtility.RevealInFinder(destFolder);
		}
		catch (System.Exception e)
		{
			EditorUtility.DisplayDialog("Clone failed", e.Message, "OK");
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
}
