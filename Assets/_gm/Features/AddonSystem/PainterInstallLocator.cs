using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace spz {

	/// <summary>One Substance Painter entry read from the Windows Uninstall / App Paths registry.</summary>
	public sealed class PainterInstallInfo {
		public string DisplayName;
		public string DisplayVersion;
		/// <summary>InstallLocation, or the folder of DisplayIcon / App Paths when that is empty.</summary>
		public string InstallLocation;
	}

	/// <summary>Where SPZ GO should install the Painter bridge, and why.</summary>
	public sealed class PainterLocation {
		/// <summary>Painter's user <c>python</c> folder (holds <c>startup/</c> and <c>modules/</c>). Empty when unknown.</summary>
		public string PythonRoot = "";
		/// <summary>Painter application folder. Empty when Painter is not installed (or not in the registry).</summary>
		public string InstallDir = "";
		/// <summary>Installed Painter version text (e.g. 12.2.0). Empty when unknown.</summary>
		public string Version = "";
		/// <summary>Which signal produced <see cref="PythonRoot"/> (for logs and messages).</summary>
		public string Source = "";
		/// <summary>True when the locator returned a folder that Painter had not created yet.</summary>
		public bool TreeCreated;
	}

	/// <summary>Disk access used by the locator. The Unity build uses <c>System.IO</c>; tests use a fake.</summary>
	public interface IPainterFileSystem {
		bool DirExists(string path);
		IEnumerable<string> SubDirs(string path);
	}

	/// <summary>Real file-system access for <see cref="PainterInstallLocator"/>. Read-only.</summary>
	public sealed class PainterDiskFileSystem : IPainterFileSystem {
		public bool DirExists(string path) {
			try { return !string.IsNullOrEmpty(path) && Directory.Exists(path); } catch { return false; }
		}
		public IEnumerable<string> SubDirs(string path) {
			try { return Directory.GetDirectories(path); } catch { return new string[0]; }
		}
	}

	/// <summary>
	/// Finds Substance Painter wherever it is installed and the user folder it actually scans.
	///
	/// Order of evidence (first hit wins for the user folder):
	///  1. Painter's own log: <c>Plugins search path : ['...\python', '...\resources\python']</c>. This
	///     is the folder the running Painter reads, so it survives Documents redirection (OneDrive) and
	///     any custom location.
	///  2. Existing user trees under each Documents root (<c>Adobe\Adobe Substance 3D Painter[ x.y]\python</c>),
	///     preferring the folder whose version matches the installed Painter, then the highest version.
	///  3. Painter is installed but has never created its user tree: create the default one under the
	///     first Documents root (Painter scans it on next start).
	///
	/// The install folder comes from the Uninstall registry (any drive, any location), then App Paths.
	/// This class has no UnityEngine dependency so it can be compiled and tested outside the editor.
	/// </summary>
	public static class PainterInstallLocator {
		static readonly Regex PluginSearchRx = new Regex(@"Plugins search path\s*:\s*\[(?<list>[^\]]*)\]", RegexOptions.Compiled);
		static readonly Regex QuotedRx = new Regex(@"'([^']*)'", RegexOptions.Compiled);
		static readonly Regex VersionRx = new Regex(@"\d+(\.\d+){0,3}", RegexOptions.Compiled);
		static readonly Regex IconIndexRx = new Regex(@",\s*-?\d+$", RegexOptions.Compiled);
		static readonly Regex FolderVersionRx = new Regex(@"Painter\s+(\d+(?:\.\d+)*)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		public const string DefaultUserFolderLeaf = "Adobe Substance 3D Painter";

		/// <summary>True for registry names such as "Adobe Substance 3D Painter" (not Designer, Sampler, Stager, ...).</summary>
		public static bool IsPainterName(string name) {
			if (string.IsNullOrEmpty(name)) return false;
			string low = name.ToLowerInvariant();
			return low.Contains("substance 3d painter") || low.Contains("substance painter");
		}

		/// <summary>Normalizes a registry or DisplayIcon value to a folder path: strips quotes and ",0" icon indexes and an exe name.</summary>
		public static string NormalizeInstallLocation(string raw) {
			if (string.IsNullOrWhiteSpace(raw)) return "";
			string s = IconIndexRx.Replace(raw.Trim().Trim('"'), "");
			s = s.Trim().Trim('"');
			if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
				s = Path.GetDirectoryName(s) ?? "";
			}
			return s.TrimEnd('\\', '/');
		}

		/// <summary>Version from text such as "12.2.0" or "Painter 12.2". Null when none.</summary>
		public static Version ParseVersionText(string text) {
			if (string.IsNullOrEmpty(text)) return null;
			var m = VersionRx.Match(text);
			if (!m.Success) return null;
			string[] parts = m.Value.Split('.');
			int a = 0, b = 0, c = 0, d = 0;
			if (parts.Length > 0) int.TryParse(parts[0], out a);
			if (parts.Length > 1) int.TryParse(parts[1], out b);
			if (parts.Length > 2) int.TryParse(parts[2], out c);
			if (parts.Length > 3) int.TryParse(parts[3], out d);
			try { return new Version(a, b, c < 0 ? 0 : c, d < 0 ? 0 : d); } catch { return null; }
		}

		/// <summary>Version after "Painter" in a folder name ("Adobe Substance 3D Painter 10.1" -> 10.1). Ignores the 3 in "3D".</summary>
		public static Version ParseFolderVersion(string folderName) {
			if (string.IsNullOrEmpty(folderName)) return new Version(0, 0);
			var m = FolderVersionRx.Match(folderName);
			if (!m.Success) return new Version(0, 0);
			return ParseVersionText(m.Groups[1].Value) ?? new Version(0, 0);
		}

		/// <summary>
		/// User plugin folders from Painter's log, last session wins. Forward slashes are normalized and
		/// resource/app folders are dropped. Only user paths (ending in <c>python</c>) are returned.
		/// </summary>
		public static List<string> ParsePluginSearchPaths(string logText) {
			var result = new List<string>();
			if (string.IsNullOrEmpty(logText)) return result;
			var all = PluginSearchRx.Matches(logText);
			if (all.Count == 0) return result;
			string list = all[all.Count - 1].Groups["list"].Value;
			foreach (Match q in QuotedRx.Matches(list)) {
				string p = q.Groups[1].Value.Replace('/', '\\').TrimEnd('\\');
				if (p.Length == 0) continue;
				if (p.IndexOf("\\resources\\", StringComparison.OrdinalIgnoreCase) >= 0) continue;
				if (!string.Equals(Path.GetFileName(p), "python", StringComparison.OrdinalIgnoreCase)) continue;
				result.Add(p);
			}
			return result;
		}

		/// <summary>The newest-looking install: an existing folder beats a recorded one, then the higher version.</summary>
		public static PainterInstallInfo PickInstall(IEnumerable<PainterInstallInfo> installs, IPainterFileSystem fs) {
			if (installs == null) return null;
			PainterInstallInfo best = null;
			bool bestExists = false;
			Version bestVer = null;
			foreach (var inst in installs) {
				if (inst == null || !IsPainterName(inst.DisplayName)) continue;
				string dir = NormalizeInstallLocation(inst.InstallLocation);
				if (dir.Length == 0) continue;
				bool exists = fs.DirExists(dir);
				Version ver = ParseVersionText(inst.DisplayVersion);
				bool better = best == null
					|| (exists && !bestExists)
					|| (exists == bestExists && Compare(ver, bestVer) > 0);
				if (better) {
					best = new PainterInstallInfo {
						DisplayName = inst.DisplayName,
						DisplayVersion = inst.DisplayVersion ?? "",
						InstallLocation = dir,
					};
					bestExists = exists;
					bestVer = ver;
				}
			}
			return best;
		}

		/// <summary>
		/// Resolves the Painter user folder and install folder. Returns a location even when only one of the
		/// two is known, so callers can explain what was found.
		/// </summary>
		public static PainterLocation Resolve(IEnumerable<PainterInstallInfo> installs, string logText,
			IList<string> documentsRoots, IPainterFileSystem fs) {
			var loc = new PainterLocation();
			PainterInstallInfo inst = PickInstall(installs, fs);
			if (inst != null) {
				loc.InstallDir = inst.InstallLocation;
				loc.Version = inst.DisplayVersion ?? "";
			}
			string installDir = loc.InstallDir;

			// 1. Painter's own log: the folder the running Painter actually scans.
			foreach (string p in ParsePluginSearchPaths(logText)) {
				if (installDir.Length > 0 && p.StartsWith(installDir + "\\", StringComparison.OrdinalIgnoreCase)) continue;
				if (!fs.DirExists(p) && !fs.DirExists(Path.GetDirectoryName(p) ?? "")) continue;
				loc.PythonRoot = p;
				loc.Source = "Painter log";
				return loc;
			}

			// 2. Existing user trees under the Documents roots.
			var trees = new List<string>();
			if (documentsRoots != null) {
				foreach (string docs in documentsRoots.Where(d => !string.IsNullOrEmpty(d))) {
					foreach (string root in CollectUserTrees(docs, fs)) {
						if (!trees.Any(t => string.Equals(t, root, StringComparison.OrdinalIgnoreCase))) trees.Add(root);
					}
				}
			}
			if (trees.Count > 0) {
				Version want = ParseVersionText(loc.Version);
				string pick = trees
					.OrderByDescending(t => want != null && SameMajorMinor(ParseFolderVersion(Path.GetFileName(t)), want) ? 1 : 0)
					.ThenByDescending(t => ParseFolderVersion(Path.GetFileName(t)))
					.First();
				loc.PythonRoot = Path.Combine(pick, "python");
				loc.Source = "Documents user folder";
				return loc;
			}

			// 3. Installed but never launched: create the default user tree (Painter scans it on start).
			if (inst != null && documentsRoots != null) {
				string docs = documentsRoots.FirstOrDefault(d => !string.IsNullOrEmpty(d));
				if (!string.IsNullOrEmpty(docs)) {
					loc.PythonRoot = Path.Combine(docs, "Adobe", DefaultUserFolderLeaf, "python");
					loc.Source = "created for installed Painter";
					loc.TreeCreated = true;
				}
			}
			return loc;
		}

		/// <summary>Folders under <paramref name="docs"/> that look like a Painter user root (no python folder required).</summary>
		public static List<string> CollectUserTrees(string docs, IPainterFileSystem fs) {
			var found = new List<string>();
			if (string.IsNullOrEmpty(docs) || !fs.DirExists(docs)) return found;
			string[] fixedRoots = {
				Path.Combine(docs, "Adobe", DefaultUserFolderLeaf),
				Path.Combine(docs, "Allegorithmic", "Substance Painter"),
				Path.Combine(docs, "Substance 3D Painter"),
			};
			foreach (string r in fixedRoots) {
				if (fs.DirExists(r)) found.Add(r);
			}
			foreach (string vendor in new[] { Path.Combine(docs, "Adobe"), Path.Combine(docs, "Allegorithmic") }) {
				if (!fs.DirExists(vendor)) continue;
				foreach (string dir in fs.SubDirs(vendor)) {
					if (!IsPainterUserRootName(Path.GetFileName(dir))) continue;
					if (!found.Any(f => string.Equals(f, dir, StringComparison.OrdinalIgnoreCase))) found.Add(dir);
				}
			}
			return found;
		}

		/// <summary>Painter user root folder name: contains "painter" and ("substance" or "allegorithmic").</summary>
		public static bool IsPainterUserRootName(string folderName) {
			if (string.IsNullOrEmpty(folderName)) return false;
			string low = folderName.ToLowerInvariant();
			return low.Contains("painter") && (low.Contains("substance") || low.Contains("allegorithmic"));
		}

		static bool SameMajorMinor(Version a, Version b) {
			return a != null && b != null && a.Major == b.Major && a.Minor == b.Minor;
		}

		static int Compare(Version a, Version b) {
			if (a == null && b == null) return 0;
			if (a == null) return -1;
			if (b == null) return 1;
			return a.CompareTo(b);
		}
	}
}
