using System;
using System.IO;

namespace spz {

	/// <summary>
	/// Keeps a TRELLIS.2 model cache (<c>code\models</c>, about 14 GB from HuggingFace) when the pack is uninstalled,
	/// so a reinstall does not download it again. Uninstall MOVES the folder out of the pack into
	/// <c>&lt;app&gt;\Gen3D_Model_Cache\&lt;pack folder&gt;\models</c>; after the reinstall unzips, it MOVES it back.
	/// Pure C# (no UnityEngine) so it can be tested in EditMode and in a standalone harness.
	/// Only the Trellis2 family calls this (see DownloadManager2).
	/// </summary>
	public static class DownloadManager2ModelCache {

		public const string FolderName = "Gen3D_Model_Cache";

		/// <summary>The pack's model cache folder (HF_HOME in tools\environment.bat; Windows is case-insensitive).</summary>
		public static string ModelsDir(string packRoot){
			return Path.Combine(packRoot, "code", "models");
		}

		/// <summary>
		/// Sum of files under the models folder. Capture HF step wrote here with no stdout meters.
		/// Read-only; not a FileSystemWatcher (spec R12).
		/// </summary>
		public static long DirectoryBytesOrZero(string dir){
			if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir)){ return 0; }
			long n = 0;
			try {
				foreach(string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)){
					try { n += new FileInfo(f).Length; } catch { /* file vanished mid-walk */ }
				}
			} catch { return n; }
			return n;
		}

		/// <summary>Where the cache waits while the pack is uninstalled. Keyed by the pack folder name.</summary>
		public static string StashDir(string appFolder, string packLeaf){
			return Path.Combine(appFolder, FolderName, packLeaf, "models");
		}

		/// <summary>
		/// Moves the pack's model cache out before the pack is deleted. Returns false (and keeps the folder where it is)
		/// when there is nothing to keep, or when an earlier stash already exists (that one is kept, nothing is deleted).
		/// </summary>
		public static bool Stash(string packRoot, string appFolder, string packLeaf, out string note){
			note = null;
			if(string.IsNullOrEmpty(packRoot) || string.IsNullOrEmpty(appFolder) || string.IsNullOrEmpty(packLeaf)){
				note = "model cache: missing path"; return false;
			}
			string src = ModelsDir(packRoot);
			string dst = StashDir(appFolder, packLeaf);
			if(!Directory.Exists(src)){ note = "model cache: none in pack"; return false; }
			if(Directory.Exists(dst)){ note = "model cache: earlier stash kept"; return false; }
			Directory.CreateDirectory(Path.GetDirectoryName(dst));
			Directory.Move(src, dst);
			note = "model cache kept";
			return true;
		}

		/// <summary>
		/// Moves a stashed cache back into a freshly unzipped pack. Returns false when there is no stash,
		/// or when the new pack already has a models folder (the new one is kept, the stash stays where it is).
		/// </summary>
		public static bool Restore(string packRoot, string appFolder, string packLeaf, out string note){
			note = null;
			if(string.IsNullOrEmpty(packRoot) || string.IsNullOrEmpty(appFolder) || string.IsNullOrEmpty(packLeaf)){
				note = "model cache: missing path"; return false;
			}
			string src = StashDir(appFolder, packLeaf);
			string dst = ModelsDir(packRoot);
			if(!Directory.Exists(src)){ return false; }
			if(Directory.Exists(dst)){ note = "model cache: pack already has a models folder"; return false; }
			string codeDir = Path.GetDirectoryName(dst);
			if(!Directory.Exists(codeDir)){ note = "model cache: pack has no code folder"; return false; }
			Directory.Move(src, dst);
			string stashPack = Path.GetDirectoryName(src);
			try {
				if(Directory.Exists(stashPack) && Directory.GetFileSystemEntries(stashPack).Length == 0){
					Directory.Delete(stashPack);
				}
			} catch { /* leftover empty folder is harmless */ }
			note = "model cache restored";
			return true;
		}
	}
}
