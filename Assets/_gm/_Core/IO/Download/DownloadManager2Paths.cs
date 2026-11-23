using System;
using System.IO;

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
			if(string.IsNullOrEmpty(rel)){ return null; }
			if(Path.IsPathRooted(rel)){ return Path.GetFullPath(rel); }
			if(string.IsNullOrEmpty(appFolder)){ return null; }
			return Path.GetFullPath(Path.Combine(appFolder, rel.Replace('/', Path.DirectorySeparatorChar)));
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
	}
}
