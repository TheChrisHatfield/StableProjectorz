using System;
using System.Collections.Generic;
using System.IO;

namespace spz {

	/// <summary>
	/// Checkpoint family from safetensors header (Forge detection prefixes). Filename is not used.
	/// </summary>
	public static class ForgeNeoCheckpointRouter {
	    struct CacheEntry {
	        public long writeTicks;
	        public ForgeNeoUnetArchitecture arch;
	    }

	    static readonly Dictionary<string, CacheEntry> _pathCache =
	        new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
	    static readonly Dictionary<string, ForgeNeoUnetArchitecture> _testOverrides =
	        new Dictionary<string, ForgeNeoUnetArchitecture>(StringComparer.OrdinalIgnoreCase);

	    static string _dirCacheFolder;
	    static long _dirCacheTicks;
	    static long _dirCacheForceUtcTicks;
	    static string[] _dirCacheNames;
	    static string[] _dirCacheFullPaths;
	    const long DirCacheForceGapTicks = 2L * TimeSpan.TicksPerSecond;

	    public static void SetTestKeys(string checkpointListName, IReadOnlyList<string> keys) =>
	        SetTestKeys(checkpointListName, keys, null);

	    public static void SetTestKeys(string checkpointListName, IReadOnlyList<string> keys, IReadOnlyDictionary<string, int> firstDim){
	        string id = ControlNetArchitectureRouter.NormalizeModelListName(checkpointListName);
	        if (string.IsNullOrEmpty(id)) return;
	        var arch = ForgeNeoUnetArchitecture.ClassifyFromKeys(keys, firstDim);
	        _testOverrides[id] = arch;
	        string stem = Path.GetFileNameWithoutExtension(id);
	        if (!string.IsNullOrEmpty(stem))
	            _testOverrides[stem] = arch;
	    }

	    public static void ClearTestKeys(){
	        _testOverrides.Clear();
	        _pathCache.Clear();
	        _dirCacheFolder = null;
	        _dirCacheNames = null;
	        _dirCacheFullPaths = null;
	        _dirCacheForceUtcTicks = 0;
	    }

	    /// <summary>Header or test keys only. <see cref="ForgeNeoUnetArchitecture.Kind.Unknown"/> if not on disk.</summary>
	    public static ForgeNeoUnetArchitecture.Kind TryClassifyKeys(string checkpointName){
	        return TryClassify(checkpointName).kind;
	    }

	    public static ForgeNeoUnetArchitecture TryClassify(string checkpointName){
	        if (string.IsNullOrEmpty(checkpointName)
	            || checkpointName.Equals("None", StringComparison.OrdinalIgnoreCase))
	            return new ForgeNeoUnetArchitecture(ForgeNeoUnetArchitecture.Kind.Unknown, "none");

	        string id = ControlNetArchitectureRouter.NormalizeModelListName(checkpointName);
	        if (_testOverrides.TryGetValue(id, out var ov)) return ov;
	        string stem = Path.GetFileNameWithoutExtension(id);
	        if (!string.IsNullOrEmpty(stem) && _testOverrides.TryGetValue(stem, out ov))
	            return ov;

	        if (TryFindLocalFile(checkpointName, out string path)
	            && TryClassifyFile(path, out var fromFile)
	            && fromFile.kind != ForgeNeoUnetArchitecture.Kind.Unknown)
	            return fromFile;

	        return new ForgeNeoUnetArchitecture(ForgeNeoUnetArchitecture.Kind.Unknown, "no_header");
	    }

	    static bool TryClassifyFile(string absolutePath, out ForgeNeoUnetArchitecture arch){
	        arch = default;
	        try {
	            long ticks = File.GetLastWriteTimeUtc(absolutePath).Ticks;
	            if (_pathCache.TryGetValue(absolutePath, out var cached) && cached.writeTicks == ticks){
	                arch = cached.arch;
	                return true;
	            }
	            if (!string.Equals(Path.GetExtension(absolutePath), ".safetensors",
	                    StringComparison.OrdinalIgnoreCase))
	                return false;
	            if (!ControlNetSafetensorsHeader.TryReadTensorIndex(absolutePath, out var names, out var dims, out _))
	                return false;
	            arch = ForgeNeoUnetArchitecture.ClassifyFromKeys(names, dims);
	            _pathCache[absolutePath] = new CacheEntry { writeTicks = ticks, arch = arch };
	            return true;
	        } catch {
	            return false;
	        }
	    }

	    static bool TryFindLocalFile(string modelListName, out string absolutePath){
	        absolutePath = "";
	        if (!SD_SysInfo_MGR.TryResolveCheckpointModelsDir(out string dir, out _))
	            return false;
	        string folder = dir.Replace('/', Path.DirectorySeparatorChar).TrimEnd('\\', '/');
	        if (!Directory.Exists(folder)) return false;

	        string want = Path.GetFileName(ControlNetArchitectureRouter.NormalizeModelListName(modelListName));
	        if (string.IsNullOrEmpty(want)) return false;
	        string wantNoExt = Path.GetFileNameWithoutExtension(want);

	        try {
	            EnsureDirCache(folder);
	            if (TryMatchCached(want, wantNoExt, out absolutePath))
	                return true;
	            // A file added under a subfolder does not update the parent folder's timestamp.
	            EnsureDirCache(folder, force: true);
	            return TryMatchCached(want, wantNoExt, out absolutePath);
	        } catch {
	            return false;
	        }
	    }

	    static bool TryMatchCached(string want, string wantNoExt, out string absolutePath){
	        absolutePath = "";
	        if (_dirCacheNames == null) return false;
	        int stemHit = -1;
	        for (int i = 0; i < _dirCacheNames.Length; i++){
	            string fn = _dirCacheNames[i];
	            if (string.Equals(fn, want, StringComparison.OrdinalIgnoreCase)){
	                absolutePath = _dirCacheFullPaths[i];
	                return true;
	            }
	            if (stemHit >= 0 || !fn.EndsWith(".safetensors", StringComparison.OrdinalIgnoreCase))
	                continue;
	            string st = Path.GetFileNameWithoutExtension(fn);
	            if (string.Equals(st, wantNoExt, StringComparison.OrdinalIgnoreCase)
	                || string.Equals(st, want, StringComparison.OrdinalIgnoreCase))
	                stemHit = i;
	        }
	        if (stemHit < 0) return false;
	        absolutePath = _dirCacheFullPaths[stemHit];
	        return true;
	    }

	    static void EnsureDirCache(string folder, bool force = false){
	        long ticks = Directory.GetLastWriteTimeUtc(folder).Ticks;
	        if (force) {
	            long now = DateTime.UtcNow.Ticks;
	            if (_dirCacheFolder == folder && _dirCacheNames != null
	                && now - _dirCacheForceUtcTicks < DirCacheForceGapTicks)
	                return;
	            _dirCacheForceUtcTicks = now;
	        } else if (_dirCacheFolder == folder && _dirCacheTicks == ticks && _dirCacheNames != null)
	            return;
	        string[] files = ListFilesIncludingSubfolders(folder);
	        _dirCacheFolder = folder;
	        _dirCacheTicks = ticks;
	        _dirCacheNames = new string[files.Length];
	        _dirCacheFullPaths = new string[files.Length];
	        for (int i = 0; i < files.Length; i++){
	            _dirCacheFullPaths[i] = files[i];
	            _dirCacheNames[i] = Path.GetFileName(files[i]);
	        }
	    }

	    static string[] ListFilesIncludingSubfolders(string folder){
	        try {
	            return Directory.GetFiles(folder, "*.safetensors", SearchOption.AllDirectories);
	        } catch (System.Exception) {
	            try { return Directory.GetFiles(folder, "*.safetensors"); }
	            catch (System.Exception) { return System.Array.Empty<string>(); }
	        }
	    }
	}
}
