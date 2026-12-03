using System;
using System.Collections.Generic;
using System.IO;

namespace spz {

	public enum DownloadManager2PackFamily {
		Unknown = 0,
		Trellis101,
		Trellis2,
		Hunyuan20,
		Hunyuan21,
	}

	public sealed class DownloadManager2BatOption {
		public string label;
		public string howToName;
		public string folderUnderPack;
		public bool recommended;
		public bool isSpz;
		public bool isGradio;
		public string resolvedPath;
		public string disabledReason;
		public bool Enabled => !string.IsNullOrEmpty(resolvedPath);
	}

	/// <summary>One top-level <c>gen3d/</c> install for the 3D SERV picker. Spec download-manager-2.</summary>
	public sealed class DownloadManager2InstalledPack {
		public string label;
		public string packRoot;
		public string startBat;
		public string sourceFolder;
		public DownloadManager2PackFamily family;
	}

	/// <summary>R4.0 family + R4.2 matrices + R4.3 *(RECOMMENDED)* aliases. Spec download-manager-2.</summary>
	public static class DownloadManager2Pack {

		public static DownloadManager2PackFamily DetectFamily(string packRoot){
			if(string.IsNullOrEmpty(packRoot) || !Directory.Exists(packRoot)){
				return DownloadManager2PackFamily.Unknown;
			}
			if(File.Exists(Path.Combine(packRoot, "run-fp16.bat"))
			   || File.Exists(Path.Combine(packRoot, "INSTRUCTIONS - HOW TO USE.txt"))){
				return DownloadManager2PackFamily.Trellis101;
			}
			string t2 = Path.Combine(packRoot, "run-stableprojectorz", "run-stableprojectorz.bat");
			if(File.Exists(t2) && !HasVramTierBats(Path.Combine(packRoot, "run-stableprojectorz"))){
				return DownloadManager2PackFamily.Trellis2;
			}
			if(Directory.Exists(Path.Combine(packRoot, "run-projectorz_(faster)"))
			   || HasFileNameContains(packRoot, "turbo-multiview")){
				return DownloadManager2PackFamily.Hunyuan20;
			}
			string rp = Path.Combine(packRoot, "run-projectorz");
			if(Directory.Exists(rp) && (HasFileNameContains(rp, "low-vram")
			                            || HasFileNameContains(rp, "med-vram")
			                            || HasFileNameContains(rp, "high-vram"))){
				return DownloadManager2PackFamily.Hunyuan21;
			}
			return DownloadManager2PackFamily.Unknown;
		}

		static bool HasVramTierBats(string dir){
			if(!Directory.Exists(dir)){ return false; }
			return HasFileNameContains(dir, "low-vram")
			       || HasFileNameContains(dir, "med-vram")
			       || HasFileNameContains(dir, "high-vram");
		}

		static bool HasFileNameContains(string dir, string token){
			try {
				if(ScanBats(dir, token)){ return true; }
				foreach(string sub in Directory.GetDirectories(dir, "run-*")){
					if(DownloadManager2Paths.IsInstallerTree(sub)){ continue; }
					if(ScanBats(sub, token)){ return true; }
				}
			} catch { }
			return false;
		}

		static bool ScanBats(string dir, string token){
			foreach(string f in Directory.GetFiles(dir, "*.bat", SearchOption.TopDirectoryOnly)){
				if(Path.GetFileName(f).IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0){
					return true;
				}
			}
			return false;
		}

		public static string ResolveBatFile(string directory, string howToBasename){
			if(string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(howToBasename) || !Directory.Exists(directory)){
				return null;
			}
			string direct = Path.Combine(directory, howToBasename);
			if(File.Exists(direct)){ return Path.GetFullPath(direct); }

			string stem = Path.GetFileNameWithoutExtension(howToBasename);
			string[] aliases = {
				stem + "-(RECOMMENDED).bat",
				stem + "-RECOMMENDED.bat",
				stem + "_(RECOMMENDED).bat",
			};
			foreach(string alias in aliases){
				string p = Path.Combine(directory, alias);
				if(File.Exists(p)){ return Path.GetFullPath(p); }
			}
			try {
				foreach(string f in Directory.GetFiles(directory, "*.bat")){
					string name = Path.GetFileName(f);
					if(name.StartsWith(stem, StringComparison.OrdinalIgnoreCase)
					   && name.IndexOf("RECOMMENDED", StringComparison.OrdinalIgnoreCase) >= 0){
						return Path.GetFullPath(f);
					}
				}
			} catch { }
			return null;
		}

		public static List<DownloadManager2BatOption> BuildPrimary(string packRoot, DownloadManager2PackFamily family){
			var list = new List<DownloadManager2BatOption>();
			switch(family){
				case DownloadManager2PackFamily.Hunyuan21:
					Add(list, packRoot, "run-projectorz", "Low VRAM", "run-stableprojectorz-low-vram.bat", false, true, false);
					Add(list, packRoot, "run-projectorz", "Medium VRAM (recommended)", "run-stableprojectorz-med-vram.bat", true, true, false);
					Add(list, packRoot, "run-projectorz", "High VRAM", "run-stableprojectorz-high-vram.bat", false, true, false);
					break;
				case DownloadManager2PackFamily.Trellis2:
					Add(list, packRoot, "run-stableprojectorz", "StableProjectorz", "run-stableprojectorz.bat", true, true, false);
					break;
				case DownloadManager2PackFamily.Hunyuan20:
					string spzDir = Directory.Exists(Path.Combine(packRoot, "run-projectorz_(faster)"))
						? "run-projectorz_(faster)" : "run-projectorz";
					Add(list, packRoot, spzDir, "turbo-multiview (recommended)", "run-stableprojectorz-turbo-multiview.bat", true, true, false);
					Add(list, packRoot, spzDir, "turbo-singleview", "run-stableprojectorz-turbo-singleview.bat", false, true, false);
					Add(list, packRoot, spzDir, "full-multiview", "run-stableprojectorz-full-multiview.bat", false, true, false);
					Add(list, packRoot, spzDir, "full-singleview", "run-stableprojectorz-full-singleview.bat", false, true, false);
					Add(list, packRoot, spzDir, "full-singleview-mini", "run-stableprojectorz-full-singleview-mini.bat", false, true, false);
					Add(list, packRoot, spzDir, "turbo-singleview-mini", "run-stableprojectorz-turbo-singleview-mini.bat", false, true, false);
					break;
				case DownloadManager2PackFamily.Trellis101:
					Add(list, packRoot, "", "Half precision (fp16)", "run-fp16.bat", true, true, false);
					Add(list, packRoot, "", "Full precision", "run.bat", false, true, false);
					break;
				default:
					DiscoverUnknown(list, packRoot, spzBand: true);
					break;
			}
			return list;
		}

		public static List<DownloadManager2BatOption> BuildGradio(string packRoot, DownloadManager2PackFamily family){
			var list = new List<DownloadManager2BatOption>();
			switch(family){
				case DownloadManager2PackFamily.Hunyuan21:
					Add(list, packRoot, "run-browser", "Browser low VRAM", "run-gradio-low-vram.bat", false, false, true);
					Add(list, packRoot, "run-browser", "Browser med VRAM (recommended)", "run-gradio-med-vram.bat", true, false, true);
					Add(list, packRoot, "run-browser", "Browser high VRAM", "run-gradio-high-vram.bat", false, false, true);
					break;
				case DownloadManager2PackFamily.Trellis2:
					Add(list, packRoot, "run-browser", "Browser / Gradio", "run-gradio.bat", false, false, true);
					break;
				case DownloadManager2PackFamily.Hunyuan20:
					string gDir = Directory.Exists(Path.Combine(packRoot, "run-browser_(slower)"))
						? "run-browser_(slower)" : "run-browser";
					Add(list, packRoot, gDir, "gradio turbo-multiview (recommended)", "run-gradio-turbo-multiview.bat", true, false, true);
					Add(list, packRoot, gDir, "gradio turbo-singleview", "run-gradio-turbo-singleview.bat", false, false, true);
					Add(list, packRoot, gDir, "gradio full-multiview", "run-gradio-full-multiview.bat", false, false, true);
					Add(list, packRoot, gDir, "gradio full-singleview", "run-gradio-full-singleview.bat", false, false, true);
					Add(list, packRoot, gDir, "gradio full-singleview-mini", "run-gradio-full-singleview-mini.bat", false, false, true);
					Add(list, packRoot, gDir, "gradio turbo-singleview-mini", "run-gradio-turbo-singleview-mini.bat", false, false, true);
					break;
				case DownloadManager2PackFamily.Trellis101:
					Add(list, packRoot, "", "Browser fp16", "run-gradio-fp16.bat", true, false, true);
					Add(list, packRoot, "", "Browser full", "run-gradio.bat", false, false, true);
					break;
				default:
					DiscoverUnknown(list, packRoot, spzBand: false);
					break;
			}
			return list;
		}

		public static List<DownloadManager2BatOption> BuildTertiary(string packRoot, DownloadManager2PackFamily family){
			var extra = new List<DownloadManager2BatOption>();
			if(string.IsNullOrEmpty(packRoot) || !Directory.Exists(packRoot)){ return extra; }
			var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach(var o in BuildPrimary(packRoot, family)){
				if(o.Enabled){ claimed.Add(Path.GetFullPath(o.resolvedPath)); }
			}
			foreach(var o in BuildGradio(packRoot, family)){
				if(o.Enabled){ claimed.Add(Path.GetFullPath(o.resolvedPath)); }
			}
			try {
				void consider(string f, string folderUnder){
					if(DownloadManager2Paths.IsInstallerTree(f)){ return; }
					string n = Path.GetFileName(f);
					if(n.Equals("activate.bat", StringComparison.OrdinalIgnoreCase)
					   || n.Equals("deactivate.bat", StringComparison.OrdinalIgnoreCase)
					   || n.Equals("environment.bat", StringComparison.OrdinalIgnoreCase)
					   || n.IndexOf("venv", StringComparison.OrdinalIgnoreCase) >= 0
					   || IsUninstallBatName(n)){
						return;
					}
					string full = Path.GetFullPath(f);
					if(claimed.Contains(full)){ return; }
					claimed.Add(full);
					ClassifyLaunchBat(n, out bool tertSpz, out bool tertGradio);
					extra.Add(new DownloadManager2BatOption {
						label = n,
						howToName = n,
						folderUnderPack = folderUnder ?? "",
						isSpz = tertSpz,
						isGradio = tertGradio,
						resolvedPath = full,
					});
				}
				foreach(string f in Directory.GetFiles(packRoot, "*.bat")){
					consider(f, "");
				}
				foreach(string d in Directory.GetDirectories(packRoot, "run-*")){
					if(d.IndexOf("python", StringComparison.OrdinalIgnoreCase) >= 0){ continue; }
					string folder = Path.GetFileName(d);
					foreach(string f in Directory.GetFiles(d, "*.bat")){
						consider(f, folder);
					}
				}
				string toolsUpdate = Path.Combine(packRoot, "tools", "update.bat");
				if(File.Exists(toolsUpdate)){
					string full = Path.GetFullPath(toolsUpdate);
					if(!claimed.Contains(full)){
						claimed.Add(full);
						extra.Add(new DownloadManager2BatOption {
							label = "update.bat",
							howToName = "update.bat",
							folderUnderPack = "tools",
							resolvedPath = full,
						});
					}
				}
			} catch { }
			return extra;
		}

		public static bool IsUninstallBatName(string fileName){
			if(string.IsNullOrEmpty(fileName)){ return false; }
			if(fileName.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return fileName.Equals("remove.bat", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Vendor uninstall script inside the pack (not invented). Spec R4.7.</summary>
		public static string FindUninstallBat(string packRoot){
			if(string.IsNullOrEmpty(packRoot) || !Directory.Exists(packRoot)){ return null; }
			try {
				string[] preferred = {
					Path.Combine(packRoot, "uninstall.bat"),
					Path.Combine(packRoot, "remove.bat"),
					Path.Combine(packRoot, "tools", "uninstall.bat"),
				};
				for(int i = 0; i < preferred.Length; i++){
					if(File.Exists(preferred[i])){ return Path.GetFullPath(preferred[i]); }
				}
				foreach(string f in Directory.GetFiles(packRoot, "*.bat")){
					if(IsUninstallBatName(Path.GetFileName(f))){ return Path.GetFullPath(f); }
				}
				foreach(string d in Directory.GetDirectories(packRoot, "run-*")){
					if(DownloadManager2Paths.IsInstallerTree(d)){ continue; }
					if(d.IndexOf("python", StringComparison.OrdinalIgnoreCase) >= 0){ continue; }
					foreach(string f in Directory.GetFiles(d, "*.bat")){
						if(IsUninstallBatName(Path.GetFileName(f))){ return Path.GetFullPath(f); }
					}
				}
			} catch { }
			return null;
		}

		public static string FindUninstallBatFromExtract(string extractAbs){
			string atExtract = FindUninstallBat(extractAbs);
			if(!string.IsNullOrEmpty(atExtract)){ return atExtract; }
			string pack = DownloadManager2Paths.ResolvePackRoot(extractAbs);
			if(string.IsNullOrEmpty(pack)
			   || string.Equals(pack, extractAbs, StringComparison.OrdinalIgnoreCase)){
				return null;
			}
			return FindUninstallBat(pack);
		}

		public static int GradioPort(DownloadManager2PackFamily family) =>
			family == DownloadManager2PackFamily.Trellis101 ? 7860 : 8080;

		public static int SpzPort => 7960;

		public static int ListenPort(DownloadManager2PackFamily family, bool isSpz, bool isGradio){
			if(isSpz){ return SpzPort; }
			if(isGradio){ return GradioPort(family); }
			return 0;
		}

		/// <summary>
		/// Filename role, not catalog family. Same hide/Stop/SERV rules for Hunyuan, Trellis, and unknown packs.
		/// Spec R4 / R7: <c>update.bat</c> is never SPZ.
		/// </summary>
		public static void ClassifyLaunchBat(string fileName, out bool isSpz, out bool isGradio){
			isSpz = false;
			isGradio = false;
			if(string.IsNullOrEmpty(fileName)){ return; }
			string n = Path.GetFileName(fileName);
			if(string.IsNullOrEmpty(n) || IsUninstallBatName(n)){ return; }
			if(n.Equals("update.bat", StringComparison.OrdinalIgnoreCase)
			   || n.Equals("activate.bat", StringComparison.OrdinalIgnoreCase)
			   || n.Equals("deactivate.bat", StringComparison.OrdinalIgnoreCase)){
				return;
			}
			isGradio = n.IndexOf("gradio", StringComparison.OrdinalIgnoreCase) >= 0
			           || n.IndexOf("browser", StringComparison.OrdinalIgnoreCase) >= 0;
			if(isGradio){ return; }
			isSpz = n.IndexOf("stableprojectorz", StringComparison.OrdinalIgnoreCase) >= 0
			        || n.IndexOf("projectorz", StringComparison.OrdinalIgnoreCase) >= 0
			        || n.Equals("run-fp16.bat", StringComparison.OrdinalIgnoreCase)
			        || n.Equals("run.bat", StringComparison.OrdinalIgnoreCase);
		}

		static void Add(
			List<DownloadManager2BatOption> list,
			string packRoot,
			string folder,
			string label,
			string howTo,
			bool recommended,
			bool isSpz,
			bool isGradio
		){
			string dir = string.IsNullOrEmpty(folder) ? packRoot : Path.Combine(packRoot, folder);
			string resolved = ResolveBatFile(dir, howTo);
			list.Add(new DownloadManager2BatOption {
				label = label,
				howToName = howTo,
				folderUnderPack = folder ?? "",
				recommended = recommended,
				isSpz = isSpz,
				isGradio = isGradio,
				resolvedPath = resolved,
				disabledReason = resolved == null ? "not in this pack folder" : null,
			});
		}

		public static string FamilyDisplayName(DownloadManager2PackFamily family, string fallbackFolderName){
			switch(family){
				case DownloadManager2PackFamily.Trellis101: return "Trellis 1.0.1";
				case DownloadManager2PackFamily.Trellis2: return "TRELLIS.2";
				case DownloadManager2PackFamily.Hunyuan20: return "Hunyuan 3D 2.0";
				case DownloadManager2PackFamily.Hunyuan21: return "Hunyuan 3D 2.1";
				default: return string.IsNullOrEmpty(fallbackFolderName) ? "3D generator" : fallbackFolderName;
			}
		}

		public static string PreferredSpzBat(string packRoot, DownloadManager2PackFamily family){
			if(string.IsNullOrEmpty(packRoot)){ return null; }
			var opts = BuildPrimary(packRoot, family);
			DownloadManager2BatOption firstSpz = null;
			DownloadManager2BatOption firstNonGradio = null;
			for(int i = 0; i < opts.Count; i++){
				var o = opts[i];
				if(!o.Enabled){ continue; }
				if(o.isGradio){ continue; }
				if(firstNonGradio == null){ firstNonGradio = o; }
				if(!o.isSpz){ continue; }
				if(o.recommended){ return o.resolvedPath; }
				if(firstSpz == null){ firstSpz = o; }
			}
			if(firstSpz != null){ return firstSpz.resolvedPath; }
			return firstNonGradio != null ? firstNonGradio.resolvedPath : null;
		}

		/// <summary>
		/// Each immediate subdirectory of <paramref name="gen3dRoot"/> is one generator.
		/// Nested pack roots (Hunyuan 2.1) stay one row. Gradio bats are not listed.
		/// </summary>
		public static List<DownloadManager2InstalledPack> ScanInstalledSpzPacks(string gen3dRoot){
			var list = new List<DownloadManager2InstalledPack>();
			if(string.IsNullOrEmpty(gen3dRoot) || !Directory.Exists(gen3dRoot)){ return list; }
			string[] tops;
			try { tops = Directory.GetDirectories(gen3dRoot); }
			catch { return list; }
			Array.Sort(tops, StringComparer.OrdinalIgnoreCase);
			foreach(string top in tops){
				if(DownloadManager2Paths.IsInstallerTree(top)){ continue; }
				string name = Path.GetFileName(top);
				if(string.IsNullOrEmpty(name) || name.StartsWith(".", StringComparison.Ordinal)){ continue; }
				string pack = DownloadManager2Paths.ResolvePackRoot(top);
				if(string.IsNullOrEmpty(pack) || !Directory.Exists(pack)){ continue; }
				var family = DetectFamily(pack);
				string bat = PreferredSpzBat(pack, family);
				if(string.IsNullOrEmpty(bat) || !File.Exists(bat)){ continue; }
				ClassifyLaunchBat(bat, out _, out bool isGradio);
				if(isGradio){ continue; }
				list.Add(new DownloadManager2InstalledPack {
					label = FamilyDisplayName(family, name),
					packRoot = pack,
					startBat = bat,
					sourceFolder = name,
					family = family,
				});
			}
			DisambiguateDuplicateLabels(list);
			return list;
		}

		static void DisambiguateDuplicateLabels(List<DownloadManager2InstalledPack> list){
			if(list == null || list.Count < 2){ return; }
			var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for(int i = 0; i < list.Count; i++){
				string lab = list[i].label ?? "";
				counts[lab] = counts.TryGetValue(lab, out int n) ? n + 1 : 1;
			}
			for(int i = 0; i < list.Count; i++){
				var p = list[i];
				if(p == null || string.IsNullOrEmpty(p.label)){ continue; }
				if(!counts.TryGetValue(p.label, out int n) || n < 2){ continue; }
				string folder = !string.IsNullOrEmpty(p.sourceFolder)
					? p.sourceFolder
					: Path.GetFileName(p.packRoot ?? "");
				if(!string.IsNullOrEmpty(folder) && p.label.IndexOf(folder, StringComparison.OrdinalIgnoreCase) < 0)
					p.label = p.label + " (" + folder + ")";
			}
		}

		static void DiscoverUnknown(List<DownloadManager2BatOption> list, string packRoot, bool spzBand){
			if(!Directory.Exists(packRoot)){ return; }
			try {
				void consider(string f){
					if(DownloadManager2Paths.IsInstallerTree(f)){ return; }
					string n = Path.GetFileName(f);
					if(n.IndexOf("venv", StringComparison.OrdinalIgnoreCase) >= 0){ return; }
					if(n.Equals("activate.bat", StringComparison.OrdinalIgnoreCase)
					   || n.Equals("deactivate.bat", StringComparison.OrdinalIgnoreCase)
					   || n.Equals("environment.bat", StringComparison.OrdinalIgnoreCase)
					   || IsUninstallBatName(n)){
						return;
					}
					ClassifyLaunchBat(n, out bool fileSpz, out bool fileGradio);
					if(spzBand){
						if(fileGradio || (!fileSpz && n.IndexOf("gradio", StringComparison.OrdinalIgnoreCase) >= 0)){
							return;
						}
					} else if(!fileGradio){
						return;
					}
					list.Add(new DownloadManager2BatOption {
						label = n,
						howToName = n,
						resolvedPath = Path.GetFullPath(f),
						isSpz = fileSpz,
						isGradio = fileGradio,
					});
				}
				foreach(string f in Directory.GetFiles(packRoot, "*.bat")){ consider(f); }
				foreach(string d in Directory.GetDirectories(packRoot, "run-*")){
					if(d.IndexOf("python", StringComparison.OrdinalIgnoreCase) >= 0){ continue; }
					foreach(string f in Directory.GetFiles(d, "*.bat")){ consider(f); }
				}
			} catch { }
		}
	}
}
