using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace spz {

	/// <summary>
	/// Catalog <c>extract_path</c> identity: app folder = parent of <c>Application.dataPath</c>,
	/// same join as <see cref="Gen3D_CatalogueRow_UI"/> Show in Explorer.
	/// Spec: docs/specs/download-manager-2 R4.0.
	/// </summary>
	public static class DownloadManager2Paths {

		public static string CanonicalRelative(string extract_path) =>
			DownloadManager2JobTable.CanonicalExtractPath(extract_path);

		public static string AbsoluteExtractPath(string extract_path, string appFolder){
			string rel = CanonicalRelative(extract_path);
			if(string.IsNullOrEmpty(rel) || string.IsNullOrEmpty(appFolder)){ return null; }
			string appFull;
			try { appFull = Path.GetFullPath(appFolder); }
			catch { return null; }
			string combined;
			try {
				if(Path.IsPathRooted(rel)){
					combined = Path.GetFullPath(rel);
				} else {
					combined = Path.GetFullPath(Path.Combine(appFull, rel.Replace('/', Path.DirectorySeparatorChar)));
				}
			} catch {
				return null;
			}
			return StaysUnderDirectory(appFull, combined) ? combined : null;
		}

		public static bool StaysUnderDirectory(string parentDir, string candidate){
			if(string.IsNullOrEmpty(parentDir) || string.IsNullOrEmpty(candidate)){ return false; }
			string parent;
			string child;
			try {
				parent = Path.GetFullPath(parentDir);
				child = Path.GetFullPath(candidate);
			} catch {
				return false;
			}
			if(parent.Length > 0 && parent[parent.Length - 1] != Path.DirectorySeparatorChar
			   && parent[parent.Length - 1] != Path.AltDirectorySeparatorChar){
				parent += Path.DirectorySeparatorChar;
			}
			return child.StartsWith(parent, StringComparison.OrdinalIgnoreCase)
			       || string.Equals(Path.GetFullPath(parentDir), child, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>Zip path the row uses (extract_path as stored) and the spec app-folder join — same disk when cwd is the app folder.</summary>
		public static string ResolveExistingZip(string extract_path, string zip_name, string appFolder){
			if(string.IsNullOrWhiteSpace(zip_name)){ return null; }
			string name = Path.GetFileName(zip_name.Trim());
			if(string.IsNullOrEmpty(name)){ return null; }
			string absDir = AbsoluteExtractPath(extract_path, appFolder);
			if(!string.IsNullOrEmpty(absDir)){
				string a = Path.Combine(absDir, name);
				if(File.Exists(a)){ return a; }
			}
			if(!string.IsNullOrEmpty(extract_path)){
				string rel = Path.Combine(extract_path, name);
				if(File.Exists(rel)){ return Path.GetFullPath(rel); }
			}
			return null;
		}

		public static bool TryDeleteExtractTree(string absoluteExtract, string appFolder){
			if(string.IsNullOrEmpty(absoluteExtract) || string.IsNullOrEmpty(appFolder)){ return false; }
			string abs;
			string app;
			try {
				abs = Path.GetFullPath(absoluteExtract);
				app = Path.GetFullPath(appFolder);
			} catch {
				return false;
			}
			if(!StaysUnderDirectory(app, abs)){ return false; }
			if(string.Equals(abs, app, StringComparison.OrdinalIgnoreCase)){ return false; }
			// Catalogue paths are app-relative: gen3d/<pack> or Build_IL2CPP/gen3d/<pack>.
			// Refuse container folders (a bad entry must never wipe every generator) and anything shallower than one pack folder.
			string rel = abs.Substring(app.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length)
				.Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				.Replace('\\', '/');
			string[] segs = rel.Split('/');
			if(segs.Length < 2){ return false; }
			string last = segs[segs.Length - 1];
			if(string.Equals(last, "gen3d", StringComparison.OrdinalIgnoreCase)
			   || string.Equals(last, "Build_IL2CPP", StringComparison.OrdinalIgnoreCase)){
				return false;
			}
			if(!Directory.Exists(abs)){ return true; }
			try {
				Directory.Delete(abs, true);
			} catch (Exception first) {
				try {
					ClearReadOnlyUnder(abs);
					TryDeleteContentsBestEffort(abs);
					if(Directory.Exists(abs)){ Directory.Delete(abs, true); }
				} catch (Exception second) {
					UnityEngine.Debug.LogWarning("[DM2] could not delete " + abs + ": " + second.Message + " (first try: " + first.Message + ")");
					return !Directory.Exists(abs);
				}
			}
			return !Directory.Exists(abs);
		}

		/// <summary>Delete what is not locked so a later retry is smaller. Leaves locked files in place.</summary>
		static void TryDeleteContentsBestEffort(string dir){
			if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir)){ return; }
			string[] files = null;
			string[] kids = null;
			try { files = Directory.GetFiles(dir); } catch { }
			if(files != null){
				for(int i = 0; i < files.Length; i++){
					try {
						var fi = new FileInfo(files[i]);
						if((fi.Attributes & FileAttributes.ReadOnly) != 0){
							fi.Attributes &= ~FileAttributes.ReadOnly;
						}
						File.Delete(files[i]);
					} catch { }
				}
			}
			try { kids = Directory.GetDirectories(dir); } catch { }
			if(kids != null){
				for(int i = 0; i < kids.Length; i++){
					TryDeleteContentsBestEffort(kids[i]);
					try { Directory.Delete(kids[i], false); } catch { }
				}
			}
		}

		static void ClearReadOnlyUnder(string dir){
			if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir)){ return; }
			try {
				var di = new DirectoryInfo(dir);
				if((di.Attributes & FileAttributes.ReadOnly) != 0){
					di.Attributes &= ~FileAttributes.ReadOnly;
				}
				foreach(var f in di.GetFiles("*", SearchOption.AllDirectories)){
					if((f.Attributes & FileAttributes.ReadOnly) != 0){
						f.Attributes &= ~FileAttributes.ReadOnly;
					}
				}
				foreach(var d in di.GetDirectories("*", SearchOption.AllDirectories)){
					if((d.Attributes & FileAttributes.ReadOnly) != 0){
						d.Attributes &= ~FileAttributes.ReadOnly;
					}
				}
			} catch { }
		}

		public static bool IsInstallerTree(string path){
			if(string.IsNullOrEmpty(path)){ return false; }
			string n = path.Replace('\\', '/');
			return n.IndexOf("/code/installer", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		static bool LooksLikePackRoot(string dir){
			if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir) || IsInstallerTree(dir)){ return false; }
			if(File.Exists(Path.Combine(dir, "run-fp16.bat"))){ return true; }
			if(File.Exists(Path.Combine(dir, "INSTRUCTIONS - HOW TO USE.txt"))){ return true; }
			if(File.Exists(Path.Combine(dir, "run-stableprojectorz", "run-stableprojectorz.bat"))){ return true; }
			if(Directory.Exists(Path.Combine(dir, "run-projectorz_(faster)"))){ return true; }
			if(Directory.Exists(Path.Combine(dir, "run-projectorz"))){ return true; }
			try {
				foreach(string f in Directory.GetFiles(dir, "run-*.bat")){
					if(!IsInstallerTree(f)){ return true; }
				}
			} catch { /* unreadable */ }
			return false;
		}

		/// <summary>Start at extract folder; walk one nested directory if needed; never launch from code/installer.</summary>
		public static string ResolvePackRoot(string absoluteExtract){
			if(string.IsNullOrEmpty(absoluteExtract) || !Directory.Exists(absoluteExtract)){
				return absoluteExtract;
			}
			if(LooksLikePackRoot(absoluteExtract)){ return absoluteExtract; }

			string[] kids;
			try { kids = Directory.GetDirectories(absoluteExtract); }
			catch { return absoluteExtract; }

			string nestedHit = null;
			foreach(string kid in kids){
				if(IsInstallerTree(kid)){ continue; }
				if(!LooksLikePackRoot(kid)){ continue; }
				if(nestedHit != null){ return absoluteExtract; }
				nestedHit = kid;
			}
			return nestedHit ?? absoluteExtract;
		}

		public static bool IsSplitVolumeFileName(string zipName){
			string name = string.IsNullOrWhiteSpace(zipName) ? null : Path.GetFileName(zipName.Trim());
			return name != null && name.Length > 4 && name[name.Length - 4] == '.'
			       && char.IsDigit(name[name.Length - 3]) && char.IsDigit(name[name.Length - 2])
			       && char.IsDigit(name[name.Length - 1]);
		}

		static bool IsHubJoinTempName(string fileName){
			if(string.IsNullOrEmpty(fileName)){ return false; }
			return fileName.StartsWith("spz-joined-", StringComparison.OrdinalIgnoreCase)
			       && fileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>True when System.IO.Compression can open the file as a zip (not a split volume fragment).</summary>
		public static bool ZipLooksReadable(string zipPath){
			if(string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)){ return false; }
			try {
				using(var zip = ZipFile.OpenRead(zipPath)){
					return zip.Entries != null;
				}
			} catch {
				return false;
			}
		}

		/// <summary>
		/// Split archives shipped as several files. Returns the ordered parts, or null when the zip is whole.
		/// Supports <c>x.zip.001, x.zip.002…</c> (byte split) and PKZIP spanned <c>x.z01…x.z99</c> + <c>x.zip</c>.
		/// The last element is the zip itself for spanned sets.
		/// </summary>
		public static string[] FindSplitZipParts(string dir, string zipName){
			if(string.IsNullOrEmpty(dir) || string.IsNullOrWhiteSpace(zipName)){ return null; }
			string name = Path.GetFileName(zipName.Trim());
			if(string.IsNullOrEmpty(name)){ return null; }
			string numBase = IsSplitVolumeFileName(name) ? name.Substring(0, name.Length - 4) : name;
			var numeric = new List<string>();
			for(int i = 1; i <= 999; i++){
				string p = Path.Combine(dir, numBase + "." + i.ToString("D3"));
				if(!File.Exists(p)){ break; }
				numeric.Add(p);
			}
			if(numeric.Count >= 2){ return numeric.ToArray(); }
			if(name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)){
				string stem = name.Substring(0, name.Length - 4);
				var spanned = new List<string>();
				for(int i = 1; i <= 99; i++){
					string p = Path.Combine(dir, stem + ".z" + i.ToString("D2"));
					if(!File.Exists(p)){ break; }
					spanned.Add(p);
				}
				string last = Path.Combine(dir, name);
				if(spanned.Count > 0 && File.Exists(last)){
					spanned.Add(last);
					return spanned.ToArray();
				}
			}
			return null;
		}

		/// <summary>Byte-concatenate ordered split parts into one zip file (both split styles join this way).</summary>
		public static bool JoinSplitZipParts(string[] parts, string outPath){
			if(parts == null || parts.Length == 0 || string.IsNullOrEmpty(outPath)){ return false; }
			for(int i = 0; i < parts.Length; i++){
				if(string.IsNullOrEmpty(parts[i]) || !File.Exists(parts[i])){ return false; }
			}
			try {
				using(var outFs = new FileStream(outPath, FileMode.Create, FileAccess.Write)){
					var buf = new byte[1 << 20];
					for(int i = 0; i < parts.Length; i++){
						using(var inFs = new FileStream(parts[i], FileMode.Open, FileAccess.Read)){
							int n;
							while((n = inFs.Read(buf, 0, buf.Length)) > 0){ outFs.Write(buf, 0, n); }
						}
					}
				}
				return true;
			} catch {
				try { if(File.Exists(outPath)){ File.Delete(outPath); } } catch { }
				return false;
			}
		}

		/// <summary>True when every landed file is a part of this job's split archive (nothing extracted yet).</summary>
		public static bool IsOnlySplitArchiveLanded(string dir, string zipName, string[] landedEntries){
			if(landedEntries == null || landedEntries.Length == 0){ return false; }
			string[] parts = FindSplitZipParts(dir, zipName);
			if(parts == null){
				if(!IsSplitVolumeFileName(zipName)){ return false; }
				string only = Path.GetFileName(zipName.Trim());
				int volumeHits = 0;
				for(int i = 0; i < landedEntries.Length; i++){
					string n = Path.GetFileName(landedEntries[i]);
					if(IsHubJoinTempName(n)){ continue; }
					if(string.Equals(n, only, StringComparison.OrdinalIgnoreCase)){ volumeHits++; continue; }
					return false;
				}
				return volumeHits > 0;
			}
			for(int i = 0; i < landedEntries.Length; i++){
				string n = Path.GetFileName(landedEntries[i]);
				if(IsHubJoinTempName(n)){ continue; }
				bool hit = false;
				for(int j = 0; j < parts.Length; j++){
					if(string.Equals(Path.GetFileName(parts[j]), n, StringComparison.OrdinalIgnoreCase)){ hit = true; break; }
				}
				if(!hit){ return false; }
			}
			return true;
		}

		public static bool ZipEntriesStayUnder(string zipPath, string destDir){
			if(string.IsNullOrEmpty(zipPath) || string.IsNullOrEmpty(destDir) || !File.Exists(zipPath)){
				return false;
			}
			string destFull;
			try { destFull = Path.GetFullPath(destDir); }
			catch { return false; }
			if(destFull.Length > 0 && destFull[destFull.Length - 1] != Path.DirectorySeparatorChar
			   && destFull[destFull.Length - 1] != Path.AltDirectorySeparatorChar){
				destFull += Path.DirectorySeparatorChar;
			}
			try {
				using(var zip = ZipFile.OpenRead(zipPath)){
					foreach(var entry in zip.Entries){
						if(string.IsNullOrEmpty(entry.FullName)){ continue; }
						string combined = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
						if(!StaysUnderDirectory(destFull, combined)){
							return false;
						}
					}
				}
			} catch {
				return false;
			}
			return true;
		}
	}
}
