using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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
		public string activeMirrorUrl;
		public string phase = "idle";
		public float lastProgress;
		public uint cmdPid;
		public bool showCommandWindow;
		public bool extracted;
		public bool launchIsSpz;
		public bool launchIsGradio;
		public float launchUnscaledStart = -1f;
		public DownloadManager2PackFamily family;
		public bool sawInstallFailContinued;
		public bool firstLaunch = true;
		public string stdoutLogPath;
		public long stdoutReadOffset;
		public float lastStdoutUnscaled = -1f;
		public readonly System.Collections.Generic.List<string> log = new System.Collections.Generic.List<string>();

		public void AddLog(string line){
			if(string.IsNullOrEmpty(line)){ return; }
			log.Add(line);
			while(log.Count > 80){ log.RemoveAt(0); }
		}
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
				phase = "downloading",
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
		DownloadManager2Dock_UI _dock;
		bool _busyRebuild;

		public int DialogueCount => _jobs.Count;
		public DownloadManager2JobTable Jobs => _jobs;

		public static string AppFolder(){
			try {
				var parent = Directory.GetParent(Application.dataPath);
				return parent != null ? parent.FullName : "";
			} catch {
				return "";
			}
		}

		public string AbsoluteExtractForJob(DownloadManager2Job job){
			if(job == null){ return null; }
			return DownloadManager2Paths.AbsoluteExtractPath(job.extract_path, AppFolder());
		}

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
			bool ok = _jobs.ObserveOrAttach(extract_path, zip_name, title, info_url, nonCommercial, mirrors);
			if(ok){ ScheduleDockRebuild(); }
			return ok;
		}

		public bool IsHubAttached(string extract_path) => _jobs.IsHubAttached(extract_path);

		public bool TryGetJob(string extract_path, out DownloadManager2Job job) =>
			_jobs.TryGet(extract_path, out job);

		public void SetActiveMirror(string extract_path, string url){
			if(_jobs.TryGet(extract_path, out var job)){
				job.activeMirrorUrl = url;
				if(!string.IsNullOrEmpty(url)){ job.phase = "downloading"; }
			}
		}

		public void ReportDownloadProgress(string extract_path, float progress){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			job.lastProgress = progress;
			if(progress < 0f){ job.phase = "failed"; }
		}

		public void OpenDock(){
			_dock = DownloadManager2Dock_UI.Ensure();
			_dock.Show();
		}

		public void CloseDock(){
			if(_dock != null){ _dock.Hide(); }
		}

		public void OpenExtractInExplorer(string extract_path){
			string abs = DownloadManager2Paths.AbsoluteExtractPath(extract_path, AppFolder());
			if(string.IsNullOrEmpty(abs)){ return; }
			abs = abs.Replace('\\', '/');
			Application.OpenURL(abs);
		}

		public void CancelDownload(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			string url = job.activeMirrorUrl;
			if(!string.IsNullOrEmpty(url) && Download_MGR.instance != null){
				Download_MGR.instance.CancelDownload(url);
			}
			job.phase = "cancelled";
			job.activeMirrorUrl = null;
			TryDeletePartialZip(job);
			ScheduleDockRebuild();
		}

		public void StopLaunch(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(job.cmdPid != 0){
				DownloadManager2Launch.StopOwnedTree(job.cmdPid);
				job.cmdPid = 0;
			}
			TryDeleteSessionLog(job);
			job.phase = DownloadManager2InstallSignals.PhaseCancelled;
			ScheduleDockRebuild();
		}

		public void LaunchBat(string extract_path, DownloadManager2BatOption opt){
			if(opt == null || !opt.Enabled){ return; }
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(job.cmdPid != 0){
				OpenDock();
				return;
			}
			bool isSpz = opt.isSpz && !opt.isGradio;
			int warnPort = isSpz ? DownloadManager2Pack.SpzPort : DownloadManager2Pack.GradioPort(job.family);
			if(DownloadManager2Launch.IsPortListening("127.0.0.1", warnPort)){
				job.phase = isSpz
					? "failed: 7960 already in use"
					: ("failed: " + warnPort + " already in use (Forge clash if 7860)");
				ScheduleDockRebuild();
				if(isSpz){ return; }
			}
			uint pid = DownloadManager2Launch.StartEntryBat(opt.resolvedPath, job.showCommandWindow, out string logPath);
			if(pid == 0){
				job.phase = DownloadManager2InstallSignals.PhaseFailed;
				ScheduleDockRebuild();
				return;
			}
			job.cmdPid = pid;
			job.launchIsSpz = isSpz;
			job.launchIsGradio = opt.isGradio;
			job.launchUnscaledStart = Time.realtimeSinceStartup;
			job.stdoutLogPath = logPath;
			job.stdoutReadOffset = 0;
			job.lastStdoutUnscaled = Time.realtimeSinceStartup;
			job.phase = DownloadManager2InstallSignals.PhaseLaunching;
			job.AddLog("cmd.exe /c " + opt.resolvedPath);
			if(isSpz){
				Connection_MGR.Set3dConnectionEndpoint("127.0.0.1", DownloadManager2Pack.SpzPort);
			}
			OpenDock();
			ScheduleDockRebuild();
		}

		void DrainStdoutLog(DownloadManager2Job job, float nowUnscaled){
			if(job == null || string.IsNullOrEmpty(job.stdoutLogPath) || !File.Exists(job.stdoutLogPath)){
				return;
			}
			try {
				using(var fs = new FileStream(job.stdoutLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)){
					if(fs.Length <= job.stdoutReadOffset){ return; }
					fs.Seek(job.stdoutReadOffset, SeekOrigin.Begin);
					using(var reader = new StreamReader(fs, detectEncodingFromByteOrderMarks: true)){
						string line;
						while((line = reader.ReadLine()) != null){
							job.AddLog(line);
							job.lastStdoutUnscaled = nowUnscaled;
							if(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(line)){
								job.sawInstallFailContinued = true;
							}
						}
						job.stdoutReadOffset = fs.Position;
					}
				}
			} catch { /* log still being written */ }
		}

		void TryDeleteSessionLog(DownloadManager2Job job){
			if(job == null || string.IsNullOrEmpty(job.stdoutLogPath)){ return; }
			string p = job.stdoutLogPath;
			job.stdoutLogPath = null;
			try {
				if(File.Exists(p)){ File.Delete(p); }
			} catch { }
		}

		void TryDeletePartialZip(DownloadManager2Job job){
			string abs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(abs) || string.IsNullOrEmpty(job.zip_name)){ return; }
			string zipPath = Path.Combine(abs, job.zip_name);
			try {
				if(File.Exists(zipPath)){ File.Delete(zipPath); }
			} catch { }
		}

		void TryExtractIfZipLanded(DownloadManager2Job job){
			if(job == null || job.extracted){ return; }
			string abs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(abs) || string.IsNullOrEmpty(job.zip_name)){ return; }
			string zipPath = Path.Combine(abs, job.zip_name);
			if(!File.Exists(zipPath)){ return; }
			if(Download_MGR.instance != null && !string.IsNullOrEmpty(job.activeMirrorUrl)
			   && Download_MGR.instance.IsDownloading(job.activeMirrorUrl)){
				return;
			}
			job.phase = "extracting";
			try {
				ZipFile.ExtractToDirectory(zipPath, abs, true);
				if(File.Exists(zipPath)){ File.Delete(zipPath); }
				job.extracted = true;
				job.phase = "idle";
				string pack = DownloadManager2Paths.ResolvePackRoot(abs);
				job.family = DownloadManager2Pack.DetectFamily(pack);
				ScheduleDockRebuild();
			} catch (Exception e) {
				job.phase = "failed: " + e.Message;
			}
		}

		void ScheduleDockRebuild(){
			if(_dock == null || !_dock.isActiveAndEnabled){ return; }
			if(_busyRebuild){ return; }
			_busyRebuild = true;
			StartCoroutine(RebuildSoon());
		}

		IEnumerator RebuildSoon(){
			yield return null;
			_busyRebuild = false;
			_dock?.RebuildJobCards();
		}

		void Update(){
			float now = Time.realtimeSinceStartup;
			foreach(var job in _jobs.AllJobs){
				if(job.lastProgress < 0f && job.phase != "cancelled"){ job.phase = "failed"; }

				if(!string.IsNullOrEmpty(job.activeMirrorUrl) && Download_MGR.instance != null
				   && Download_MGR.instance.IsDownloading(job.activeMirrorUrl)){
					job.phase = "downloading";
				} else {
					TryExtractIfZipLanded(job);
				}

				if(job.cmdPid != 0){
					DrainStdoutLog(job, now);
					if(job.launchIsSpz){
						bool pingOk = Connection_MGR.is_3d_connected;
						float elapsed = now - job.launchUnscaledStart;
						bool stall = !job.showCommandWindow
							&& job.lastStdoutUnscaled >= 0f
							&& (now - job.lastStdoutUnscaled) >= 600f
							&& !DownloadManager2Launch.IsPortListening("127.0.0.1", DownloadManager2Pack.SpzPort);
						string next = DownloadManager2InstallSignals.NextSpzPhase(
							pingOk,
							job.sawInstallFailContinued,
							job.phase == DownloadManager2InstallSignals.PhaseCancelled,
							elapsed,
							job.firstLaunch,
							stall);
						if(next == DownloadManager2InstallSignals.PhaseReady && job.firstLaunch){
							job.firstLaunch = false;
						}
						job.phase = next;
					}
				}
			}
		}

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
