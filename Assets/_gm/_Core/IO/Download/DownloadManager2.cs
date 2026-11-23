using System;
using System.Collections.Generic;
using UnityEngine;

namespace spz {

	/// <summary>
	/// One hub dialogue for a catalog generator. Keyed by catalog <c>extract_path</c>
	/// (docs/specs/download-manager-2). Does not own GET — <see cref="Download_MGR"/> does.
	/// </summary>
	public sealed class DownloadManager2Job {
		public string extract_path;
		public string zip_name;
		public string title;
		public string info_url;
		public bool nonCommercial;
		public string[] mirrors;
	}


	/// <summary>
	/// In-memory job table: at most one dialogue per canonical <c>extract_path</c>.
	/// Missing extract_path or zip_name refuses attach (spec R1 / frozen linkage).
	/// </summary>
	public sealed class DownloadManager2JobTable {

		readonly Dictionary<string, DownloadManager2Job> _byExtract =
			new Dictionary<string, DownloadManager2Job>(StringComparer.OrdinalIgnoreCase);

		public int Count => _byExtract.Count;

		public static string CanonicalExtractPath(string extract_path){
			if(string.IsNullOrWhiteSpace(extract_path)){ return null; }
			return extract_path.Trim().Replace('\\', '/').TrimEnd('/');
		}

		public bool ObserveOrAttach(
			string extract_path,
			string zip_name,
			string title,
			string info_url,
			bool nonCommercial = false,
			string[] mirrors = null
		){
			if(string.IsNullOrWhiteSpace(zip_name)){ return false; }
			string key = CanonicalExtractPath(extract_path);
			if(string.IsNullOrEmpty(key)){ return false; }

			if(_byExtract.TryGetValue(key, out DownloadManager2Job existing)){
				if(!string.IsNullOrEmpty(title)){ existing.title = title; }
				if(!string.IsNullOrEmpty(info_url)){ existing.info_url = info_url; }
				if(mirrors != null && mirrors.Length > 0){ existing.mirrors = mirrors; }
				existing.nonCommercial = nonCommercial;
				existing.zip_name = zip_name.Trim();
				return true;
			}

			_byExtract[key] = new DownloadManager2Job {
				extract_path = key,
				zip_name = zip_name.Trim(),
				title = title ?? "",
				info_url = info_url ?? "",
				nonCommercial = nonCommercial,
				mirrors = mirrors,
			};
			return true;
		}

		public bool IsHubAttached(string extract_path){
			string key = CanonicalExtractPath(extract_path);
			return !string.IsNullOrEmpty(key) && _byExtract.ContainsKey(key);
		}

		public bool TryGet(string extract_path, out DownloadManager2Job job){
			job = null;
			string key = CanonicalExtractPath(extract_path);
			if(string.IsNullOrEmpty(key)){ return false; }
			return _byExtract.TryGetValue(key, out job);
		}

		public IReadOnlyCollection<DownloadManager2Job> AllJobs => _byExtract.Values;
	}


	/// <summary>
	/// Persistent Download Manager 2.0 hub singleton. Sibling of <see cref="Download_MGR"/>
	/// (never parent/child — dock destroy must not abort ControlNet GETs).
	/// Spec: docs/specs/download-manager-2 (R1). Catalog Download stays on the row.
	/// </summary>
	public class DownloadManager2 : MonoBehaviour {

		public static DownloadManager2 instance { get; private set; } = null;

		readonly DownloadManager2JobTable _jobs = new DownloadManager2JobTable();

		public int DialogueCount => _jobs.Count;
		public DownloadManager2JobTable Jobs => _jobs;

		/// <summary>Create a root GameObject if the scene has no hub yet. Does not parent under Download_MGR.</summary>
		public static DownloadManager2 EnsureExists(){
			if(instance != null){ return instance; }
			var go = new GameObject("DownloadManager2");
			return go.AddComponent<DownloadManager2>();
		}

		public bool ObserveOrAttach(
			string extract_path,
			string zip_name,
			string title,
			string info_url,
			bool nonCommercial = false,
			string[] mirrors = null
		){
			return _jobs.ObserveOrAttach(extract_path, zip_name, title, info_url, nonCommercial, mirrors);
		}

		public bool IsHubAttached(string extract_path) => _jobs.IsHubAttached(extract_path);

		public bool TryGetJob(string extract_path, out DownloadManager2Job job) =>
			_jobs.TryGet(extract_path, out job);

		void Awake(){
			if(instance != null && instance != this){
				DestroyImmediate(this);
				return;
			}
			instance = this;
		}

		void OnDestroy(){
			if(instance == this){ instance = null; }
		}
	}
}
