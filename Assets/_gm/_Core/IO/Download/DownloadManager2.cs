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
		public string stdoutRemainder = "";
		public float lastStdoutUnscaled = -1f;
		public float nextPidProbeUnscaled;
		public float nextExtractUnscaled;
		public string lastUiPhase;
		public readonly System.Collections.Generic.List<string> log = new System.Collections.Generic.List<string>();

		public void AddLog(string line){
			if(string.IsNullOrEmpty(line)){ return; }
			line = line.Trim();
			if(line.Length == 0){ return; }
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
			zip_name = Path.GetFileName(zip_name.Trim());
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
		float _nextPortProbeUnscaled;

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
			var found = FindFirstObjectByType<DownloadManager2>(FindObjectsInactive.Include);
			if(found != null){
				instance = found;
				return found;
			}
			var go = new GameObject("DownloadManager2");
			go.hideFlags = HideFlags.DontSave;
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
				ScheduleDockRebuild();
			}
		}

		public void ReportDownloadProgress(string extract_path, float progress){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(job.phase == DownloadManager2InstallSignals.PhaseCancelled){ return; }
			float prev = job.lastProgress;
			job.lastProgress = progress;
			if(progress < 0f && job.cmdPid == 0){
				job.phase = DownloadManager2InstallSignals.PhaseFailed;
			}
			if(progress < 0f || Mathf.Abs(progress - prev) >= 0.05f){
				ScheduleDockRebuild();
			}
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
			if(!Directory.Exists(abs)){
				string parent = Directory.GetParent(abs)?.FullName;
				if(!string.IsNullOrEmpty(parent) && Directory.Exists(parent)){ abs = parent; }
			}
			abs = abs.Replace('\\', '/');
			Application.OpenURL(abs);
		}

		public void CancelDownload(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			string url = job.activeMirrorUrl;
			if(!string.IsNullOrEmpty(url) && Download_MGR.instance != null){
				Download_MGR.instance.CancelDownload(url);
			}
			job.phase = DownloadManager2InstallSignals.PhaseCancelled;
			job.activeMirrorUrl = null;
			TryDeletePartialZip(job);
			ScheduleDockRebuild();
		}

		public void StopLaunch(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(job.cmdPid == 0){ return; }
			DownloadManager2Launch.StopOwnedTree(job.cmdPid);
			job.cmdPid = 0;
			FlushStdoutRemainder(job);
			TryDeleteSessionLog(job);
			job.phase = DownloadManager2InstallSignals.PhaseCancelled;
			ScheduleDockRebuild();
		}

		public void LaunchBat(string extract_path, DownloadManager2BatOption opt){
			if(opt == null || !opt.Enabled){ return; }
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			string packAbs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(packAbs)
			   || !DownloadManager2Paths.StaysUnderDirectory(packAbs, opt.resolvedPath)){
				job.phase = "failed: bat outside pack folder";
				ScheduleDockRebuild();
				return;
			}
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
			job.sawInstallFailContinued = false;
			job.launchUnscaledStart = Time.realtimeSinceStartup;
			job.stdoutLogPath = logPath;
			job.stdoutReadOffset = 0;
			job.stdoutRemainder = "";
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
					long remain = fs.Length - job.stdoutReadOffset;
					int toRead = remain > 65536L ? 65536 : (int)remain;
					var buf = new byte[toRead];
					int n = fs.Read(buf, 0, buf.Length);
					job.stdoutReadOffset += n;
					string chunk = (job.stdoutRemainder ?? "") + System.Text.Encoding.UTF8.GetString(buf, 0, n);
					int start = 0;
					for(int i = 0; i < chunk.Length; i++){
						if(chunk[i] != '\n'){ continue; }
						string line = chunk.Substring(start, i - start).TrimEnd('\r');
						start = i + 1;
						job.AddLog(line);
						job.lastStdoutUnscaled = nowUnscaled;
						if(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(line)){
							job.sawInstallFailContinued = true;
						}
					}
					job.stdoutRemainder = start < chunk.Length ? chunk.Substring(start) : "";
					if(job.stdoutRemainder.Length > 32768){
						job.stdoutRemainder = job.stdoutRemainder.Substring(job.stdoutRemainder.Length - 32768);
					}
				}
			} catch { /* log still being written */ }
		}

		void FlushStdoutRemainder(DownloadManager2Job job){
			if(job == null){ return; }
			DrainStdoutLog(job, Time.realtimeSinceStartup);
			if(string.IsNullOrEmpty(job.stdoutRemainder)){ return; }
			string leftover = job.stdoutRemainder.Trim();
			job.stdoutRemainder = "";
			if(string.IsNullOrEmpty(leftover)){ return; }
			job.AddLog(leftover);
			if(DownloadManager2InstallSignals.LooksLikePipOrInstallPyFailure(leftover)){
				job.sawInstallFailContinued = true;
			}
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
			if(job == null || job.extracted){ return; }
			string zipPath = DownloadManager2Paths.ResolveExistingZip(job.extract_path, job.zip_name, AppFolder());
			if(string.IsNullOrEmpty(zipPath)){ return; }
			try {
				if(File.Exists(zipPath)){ File.Delete(zipPath); }
			} catch { }
		}

		void TryExtractIfZipLanded(DownloadManager2Job job){
			if(job == null || job.extracted){ return; }
			if(job.cmdPid != 0){ return; }
			if(job.phase == DownloadManager2InstallSignals.PhaseCancelled){ return; }
			if(Time.realtimeSinceStartup < job.nextExtractUnscaled){ return; }
			string abs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(abs) || string.IsNullOrEmpty(job.zip_name)){ return; }
			string zipPath = DownloadManager2Paths.ResolveExistingZip(job.extract_path, job.zip_name, AppFolder());
			if(string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)){ return; }
			if(Download_MGR.instance != null && !string.IsNullOrEmpty(job.activeMirrorUrl)
			   && Download_MGR.instance.IsDownloading(job.activeMirrorUrl)){
				return;
			}
			job.phase = "extracting";
			try {
				if(!DownloadManager2Paths.ZipEntriesStayUnder(zipPath, abs)){
					job.phase = "failed: zip not extractable";
					job.nextExtractUnscaled = Time.realtimeSinceStartup + 2f;
					return;
				}
				Directory.CreateDirectory(abs);
				ZipFile.ExtractToDirectory(zipPath, abs, true);
				if(File.Exists(zipPath)){ File.Delete(zipPath); }
				job.extracted = true;
				job.phase = "idle";
				string pack = DownloadManager2Paths.ResolvePackRoot(abs);
				job.family = DownloadManager2Pack.DetectFamily(pack);
				ScheduleDockRebuild();
			} catch (Exception e) {
				if(!File.Exists(zipPath) && Directory.Exists(abs)
				   && DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(abs))
				      != DownloadManager2PackFamily.Unknown){
					job.extracted = true;
					job.phase = "idle";
					job.family = DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(abs));
					ScheduleDockRebuild();
					return;
				}
				job.nextExtractUnscaled = Time.realtimeSinceStartup + 2f;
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
			if(this == null){ yield break; }
			if(_dock != null && _dock.isActiveAndEnabled){
				_dock.RebuildJobCards();
			}
		}

		void Update(){
			float now = Time.realtimeSinceStartup;
			bool needUi = false;
			var snapshot = new List<DownloadManager2Job>(_jobs.AllJobs);
			for(int i = 0; i < snapshot.Count; i++){
				var job = snapshot[i];
				bool cancelled = job.phase == DownloadManager2InstallSignals.PhaseCancelled;
				bool downloading = !cancelled
					&& !string.IsNullOrEmpty(job.activeMirrorUrl)
					&& Download_MGR.instance != null
					&& Download_MGR.instance.IsDownloading(job.activeMirrorUrl);
				if(cancelled){
					/* dock Cancel wins over GET fail sentinel and extract */
				} else if(downloading){
					job.phase = job.lastProgress < 0f
						? DownloadManager2InstallSignals.PhaseFailed
						: "downloading";
				} else {
					TryExtractIfZipLanded(job);
				}

				if(job.cmdPid != 0){
					DrainStdoutLog(job, now);
					if(now >= job.nextPidProbeUnscaled){
						job.nextPidProbeUnscaled = now + 2f;
						if(!DownloadManager2Launch.IsOwnedProcessRunning(job.cmdPid)){
							FlushStdoutRemainder(job);
							uint dead = job.cmdPid;
							job.cmdPid = 0;
							job.AddLog("process " + dead + " exited");
							if(job.phase != DownloadManager2InstallSignals.PhaseCancelled
							   && job.phase != DownloadManager2InstallSignals.PhaseReady){
								if(job.launchIsSpz && !Connection_MGR.is_3d_connected){
									job.phase = DownloadManager2InstallSignals.PhaseFailed;
								} else if(!job.launchIsSpz){
									job.phase = "idle";
								}
							}
						}
					}
					if(job.cmdPid != 0 && job.launchIsSpz){
						bool pingOk = Connection_MGR.is_3d_connected;
						float elapsed = now - job.launchUnscaledStart;
						bool stall = false;
						if(!job.showCommandWindow
						   && job.lastStdoutUnscaled >= 0f
						   && (now - job.lastStdoutUnscaled) >= 600f
						   && now >= _nextPortProbeUnscaled){
							_nextPortProbeUnscaled = now + 2f;
							stall = !DownloadManager2Launch.IsPortListening("127.0.0.1", DownloadManager2Pack.SpzPort);
						}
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
				if(job.phase != job.lastUiPhase){
					job.lastUiPhase = job.phase;
					needUi = true;
				}
			}
			if(needUi){ ScheduleDockRebuild(); }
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
