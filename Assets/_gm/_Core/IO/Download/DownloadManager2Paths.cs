using System;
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
