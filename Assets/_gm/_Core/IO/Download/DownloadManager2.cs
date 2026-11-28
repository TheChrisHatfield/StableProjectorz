using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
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
		/// <summary>Per-file bytes from backend output: file name -> [doneMB, totalMB]. Cleared per run.</summary>
		public readonly Dictionary<string, double[]> fileBytes = new Dictionary<string, double[]>();
		public bool HasFileBytes => fileBytes.Count > 0;
		/// <summary>Total file count announced by the backend (0 = unknown). Cleared per run.</summary>
		public int announcedFileCount;
		/// <summary>Backend's own total size in MB (e.g. "~14GB total"), 0 = not stated. Cleared per run. Sampler prior.</summary>
		public double expectedTotalMB;
		/// <summary>True after "~14GB total" — that figure is the HF/models step, not pip+torch already on disk. Capture 20261127.</summary>
		public bool modelsStepPrior;
		/// <summary>code/models size when that step started. Capture: HF names had no meters; folder grew ~13 GB.</summary>
		public long modelsFolderBytesAtStart = -1;
		public float nextModelsSampleUnscaled;
		/// <summary>pip <c>requirements-lock.txt (line N)</c>. 0 = not in the index-resolve stretch.</summary>
		public int pipLockLine;
		/// <summary>Lockfile entry count (0 = unknown). Drives package N of M while NGC index retries eat ~4 min/line.</summary>
		public int pipLockTotal;
		public int pipLockLineAtFirst;
		public float pipLockFirstUnscaled = -1f;
		/// <summary>Consecutive pip <c>Downloading *.whl (N MB)</c> banners in a short window. Capture dumped dozens in 1 s after resolve.</summary>
		public int pipBannerBurst;
		public float lastPipBannerUnscaled = -1f;
		/// <summary>True after <c>Installing collected packages</c> until <c>Successfully installed</c>. Capture: torch meter was already 100% for ~3.5 min of unpack (disk still dropping).</summary>
		public bool pipUnpacking;
		/// <summary>pip's own <c>eta H:MM:SS</c> on a meter line (capture script speed/eta fields). -1 = none.</summary>
		public float pipMeterEtaSeconds = -1f;
		/// <summary>pip's own <c>N MB/s</c> on a meter line. 0 = none.</summary>
		public double pipMeterMBps;
		public long packDriveFreeBytesAtSample = -1;
		public float nextPackDriveSampleUnscaled;
		/// <summary>Seconds since the installer last printed a line (launch phase). Drives the "no new output" status.</summary>
		public float silentForSeconds;
		/// <summary>True after the bat printed a real meter. Distinguishes that from the zip GET leftover 1.0.</summary>
		public bool sawInstallerMeter;
		/// <summary>Combined fraction across every file seen so far. Capped below 1 until the phase moves on.</summary>
		public float FileBytesFraction(){
			double done = 0, total = 0;
			foreach(var kv in fileBytes){ done += kv.Value[0]; total += kv.Value[1]; }
			if(total <= 0){ return 0f; }
			return (float)Math.Min(0.999, done / total);
		}
		/// <summary>0 idle · 1 unzip worker · 2 ok · 3 fail (worker writes 2/3).</summary>
		public volatile int extractState;
		/// <summary>Bumped on Cancel so a stale unzip worker cannot mark the next GET extracted.</summary>
		public volatile int extractGen;
		/// <summary>Unzip workers still running for this job (incl. abandoned ones). Uninstall delete waits for 0.</summary>
		public int extractWorkersRunning;
		public string extractError;
		/// <summary>Live file names during unzip (worker writes, dock reads). Spec: unpack confirmation.</summary>
		public DownloadManager2UnpackFeed unpackFeed = new DownloadManager2UnpackFeed();
		public uint cmdPid;
		/// <summary>cmd plus descendants; survives <c>cmd.exe /c</c> exiting while python stays up.</summary>
		public readonly List<uint> ownedPids = new List<uint>();
		public bool showCommandWindow;
		/// <summary>True while a prompt (Y/N, press a key) is waiting in the bat console. Set by the log drain.</summary>
		public bool waitingForInput;
		/// <summary>Newest short command-window activity label for the dock card (null = none yet).</summary>
		public string liveActivity;
		public bool extracted;
		public bool launchIsSpz;
		public bool launchIsGradio;
		/// <summary>Gradio/SPZ port was already bound before this job spawned — do not treat that as our server.</summary>
		public bool listenPortBusyAtLaunch;
		public bool cachedListenOk;
		/// <summary>cmd tree gone while python may still be starting (reparented). Keep waiting for /ping.</summary>
		public bool launchDetached;
		public float launchUnscaledStart = -1f;
		public DownloadManager2PackFamily family;
		public bool sawInstallFailContinued;
		/// <summary>True once the bat log showed the 3D server starting. Gates the launcher-exit detach.</summary>
		public bool sawServerStarting;
		public bool firstLaunch = true;
		public string stdoutLogPath;
		public long stdoutReadOffset;
		public string stdoutRemainder = "";
		// True when the last byte read was a bare \r, so a \n at the start of the next read is the same line break.
		public bool stdoutEndedWithCr;
		/// <summary>Last "Downloading NAME from…" banner; names the following colon-less byte meter.</summary>
		public string pendingFileLabel;
		public float lastStdoutUnscaled = -1f;
		public float nextPidProbeUnscaled;
		public float nextExtractUnscaled;
		public string lastUiPhase;
		/// <summary>0 none · 1 Cancel download · 2 Stop. Dock rebuilds when this changes.</summary>
		public int lastStopUiMode;
		public bool uninstalling;
		public bool uninstallBatStarted;
		/// <summary>0 idle · 1 deleting extract_path on a worker · 2 gone · 3 still on disk.</summary>
		public volatile int uninstallDeleteState;
		/// <summary>Every mirror URL this job has started. Cancel/uninstall abort all of them, not only the latest.</summary>
		public readonly System.Collections.Generic.HashSet<string> startedMirrorUrls = new System.Collections.Generic.HashSet<string>();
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

		public bool Remove(string extract_path){
			string key = CanonicalExtractPath(extract_path);
			if(string.IsNullOrEmpty(key)){ return false; }
			return _byExtract.Remove(key);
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
		bool _rebuildQueued;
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
			int n = _jobs.Count;
			bool ok = _jobs.ObserveOrAttach(extract_path, zip_name, title, info_url, nonCommercial, mirrors);
			if(ok && _jobs.Count > n){ ScheduleDockRebuild(); }
			return ok;
		}

		public bool IsHubAttached(string extract_path) => _jobs.IsHubAttached(extract_path);

		public bool TryGetJob(string extract_path, out DownloadManager2Job job) =>
			_jobs.TryGet(extract_path, out job);

		public bool JobBlocksCatalogGet(string extract_path){
			return TryGetJob(extract_path, out var job) && JobBlocksCatalogGet(job);
		}

		public static bool JobBlocksCatalogGet(DownloadManager2Job job){
			if(job == null){ return false; }
			if(job.uninstalling){ return true; }
			if(job.uninstallDeleteState != 0){ return true; }
			return job.phase == DownloadManager2InstallSignals.PhaseUninstalling;
		}

		public void SetActiveMirror(string extract_path, string url){
			if(_jobs.TryGet(extract_path, out var job)){
				if(JobBlocksCatalogGet(job)){ return; }
				job.activeMirrorUrl = url;
				if(!string.IsNullOrEmpty(url)){ job.startedMirrorUrls.Add(url); }
				if(!string.IsNullOrEmpty(url) && !JobLaunchOwnsPhase(job)){
					job.phase = "downloading";
				}
				if(_dock != null && _dock.isActiveAndEnabled){
					_dock.PumpLiveMeters();
				}
			}
		}

		public void ReportDownloadProgress(string extract_path, float progress){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(JobBlocksCatalogGet(job)
			   || job.phase == DownloadManager2InstallSignals.PhaseCancelled){
				return;
			}
			job.lastProgress = progress;
			if(JobLaunchOwnsPhase(job)){
				if(_dock != null && _dock.isActiveAndEnabled){
					_dock.PumpLiveMeters();
				}
				return;
			}
			if(progress < 0f){
				job.phase = DownloadManager2InstallSignals.PhaseFailed;
				ScheduleDockRebuild();
				return;
			}
			if(job.phase != "extracting" && job.extractState != 1){
				job.phase = "downloading";
			}
			if(_dock != null && _dock.isActiveAndEnabled){
				_dock.PumpLiveMeters();
			}
		}

		public void OpenDock(){
			_dock = DownloadManager2Dock_UI.Ensure();
			if(_dock == null){ return; }
			_dock.Show();
		}

		/// <summary>
		/// Refresh job cards if the dock is already open. Must not show the dock —
		/// catalogue fetch / landed-folder attach is not a Download Manager click (R1).
		/// </summary>
		public void RequestDockRebuild(){
			ScheduleDockRebuild();
		}

		public void CloseDock(){
			DownloadManager2Dock_UI.HideSingleton();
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

		/// <summary>Abort every mirror GET this job started. Finished URLs are a no-op in Download_MGR.</summary>
		static void CancelAllMirrorDownloads(DownloadManager2Job job){
			if(job == null){ return; }
			if(Download_MGR.instance != null){
				foreach(string u in job.startedMirrorUrls){
					if(!string.IsNullOrEmpty(u)){ Download_MGR.instance.CancelDownload(u); }
				}
			}
			job.startedMirrorUrls.Clear();
			job.activeMirrorUrl = null;
		}

		public void CancelDownload(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(JobBlocksCatalogGet(job)){ return; }
			CancelAllMirrorDownloads(job);
			Interlocked.Increment(ref job.extractGen);
			job.extractState = 0;
			if(job.extracted){
				if(!JobLaunchOwnsPhase(job)
				   && job.phase != DownloadManager2InstallSignals.PhaseCancelled){
					job.phase = "idle";
				}
			} else {
				job.phase = DownloadManager2InstallSignals.PhaseCancelled;
				TryDeletePartialZip(job);
			}
			ScheduleDockRebuild();
		}

		/// <summary>
		/// One dock control: cancel the in-flight GET and/or stop the hub-owned process tree.
		/// Spec R4.6 — Cancel vs Stop are not two always-visible pills.
		/// </summary>
		public void StopOrCancel(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job) || job == null){ return; }
			bool stopProc = JobHasOwnedProcess(job) || job.launchDetached;
			bool cancelGet = JobHasCancelableGet(job);
			if(stopProc){ StopLaunch(extract_path); }
			if(cancelGet){ CancelDownload(extract_path); }
		}

		public static bool IsJobDownloadInFlight(DownloadManager2Job job){
			if(job == null || string.IsNullOrEmpty(job.activeMirrorUrl)){ return false; }
			return Download_MGR.instance != null && Download_MGR.instance.IsDownloading(job.activeMirrorUrl);
		}

		/// <summary>GET or unzip the user can still abort (not a hub-owned cmd tree).</summary>
		public static bool JobHasCancelableGet(DownloadManager2Job job){
			if(job == null){ return false; }
			if(JobBlocksCatalogGet(job)
			   || job.phase == DownloadManager2InstallSignals.PhaseUninstalled
			   || job.phase == DownloadManager2InstallSignals.PhaseCancelled){
				return false;
			}
			if(IsJobDownloadInFlight(job)){ return true; }
			if(job.extractState == 1 || job.phase == "extracting"){ return true; }
			if(job.extracted){ return false; }
			return job.phase == "downloading";
		}

		public static bool JobHasStoppableWork(DownloadManager2Job job){
			return JobHasOwnedProcess(job)
				|| (job != null && job.launchDetached)
				|| JobHasCancelableGet(job);
		}

		const string WaitingAnswerLabel = "Waiting for your answer in the command window…";

		public static bool JobHasOwnedProcess(DownloadManager2Job job){
			return job != null && (job.cmdPid != 0 || job.ownedPids.Count > 0);
		}

		public static bool JobLaunchOwnsPhase(DownloadManager2Job job){
			if(job == null){ return false; }
			if(JobHasOwnedProcess(job) || job.launchDetached){ return true; }
			string p = job.phase;
			if(string.IsNullOrEmpty(p)){ return false; }
			return p == DownloadManager2InstallSignals.PhaseLaunching
				|| p == DownloadManager2InstallSignals.PhaseInstalling
				|| p == DownloadManager2InstallSignals.PhaseWaitingPing
				|| p == DownloadManager2InstallSignals.PhaseWaitingBrowser
				|| p == DownloadManager2InstallSignals.PhaseReady
				|| p == DownloadManager2InstallSignals.PhaseBrowserReady
				|| p == DownloadManager2InstallSignals.PhaseInstallFailedContinued;
		}

		/// <summary>Second entry bat while this pack is still starting. Ready is allowed (port mutex still warns).</summary>
		public static bool JobBlocksNewLaunch(DownloadManager2Job job){
			if(job == null){ return false; }
			if(JobHasOwnedProcess(job) || job.launchDetached){ return true; }
			string p = job.phase;
			return p == DownloadManager2InstallSignals.PhaseLaunching
				|| p == DownloadManager2InstallSignals.PhaseInstalling
				|| p == DownloadManager2InstallSignals.PhaseWaitingPing
				|| p == DownloadManager2InstallSignals.PhaseWaitingBrowser
				|| p == DownloadManager2InstallSignals.PhaseInstallFailedContinued;
		}

		static bool JobExtractMaySetPhase(DownloadManager2Job job){
			if(job == null || JobLaunchOwnsPhase(job) || JobBlocksCatalogGet(job)){ return false; }
			string p = job.phase;
			if(string.IsNullOrEmpty(p) || p == "idle" || p == "downloading" || p == "extracting"){
				return true;
			}
			return false;
		}

		public static int StopUiMode(DownloadManager2Job job){
			if(job == null){ return 0; }
			if(JobHasOwnedProcess(job) || job.launchDetached){ return 2; }
			if(JobHasCancelableGet(job)){ return 1; }
			return 0;
		}

		public void StopLaunch(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(job.cmdPid == 0 && job.ownedPids.Count == 0){
				if(job.uninstalling){ FinishUninstallFolderRoute(job); return; }
				if(!job.launchDetached){ return; }
				job.launchDetached = false;
				job.phase = DownloadManager2InstallSignals.PhaseCancelled;
				ScheduleDockRebuild();
				return;
			}
			ClearOwnedProcess(job);
			FlushStdoutRemainder(job);
			TryDeleteSessionLog(job);
			if(job.uninstalling){
				FinishUninstallFolderRoute(job);
				return;
			}
			job.phase = DownloadManager2InstallSignals.PhaseCancelled;
			ScheduleDockRebuild();
		}

		/// <summary>
		/// Dual uninstall: vendor uninstall bat (if present) then delete catalog extract_path.
		/// Spec R4.7. Confirm before calling.
		/// </summary>
		public void RequestUninstall(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job) || job == null){ return; }
			if(JobBlocksCatalogGet(job)
			   || job.phase == DownloadManager2InstallSignals.PhaseUninstalled){
				return;
			}
			if(job.launchDetached && !JobHasOwnedProcess(job)){
				job.phase = DownloadManager2InstallSignals.PhaseUninstallBlockedByServer;
				job.AddLog("uninstall blocked: 3D server may still be running");
				OpenDock();
				ScheduleDockRebuild();
				return;
			}
			string key = job.extract_path;
			// Destructive: never delete without the confirmation prompt (AddonManager_UI does the same).
			if(ConfirmPopup_UI.instance == null){
				job.AddLog("uninstall refused: confirmation popup missing");
				OpenDock();
				ScheduleDockRebuild();
				return;
			}
			if(ConfirmPopup_UI.instance.IsCloseProgramPrompt){ return; }
			bool runningNow = JobHasOwnedProcess(job);
			ConfirmPopup_UI.instance.Show(
				runningNow
					? "Remove this generator from your computer?\nIts running window will be stopped first. If it has its own uninstall steps, those run next, then its folder is deleted."
					: "Remove this generator from your computer?\nIf it has its own uninstall steps, those run first, then its folder is deleted.",
				() => BeginUninstall(key),
				null,
				"Uninstall",
				"Keep");
		}

		public void BeginUninstall(string extract_path){
			if(!_jobs.TryGet(extract_path, out var job) || job == null){ return; }
			if(job.uninstalling){ return; }
			if(job.launchDetached && !JobHasOwnedProcess(job)){
				job.phase = DownloadManager2InstallSignals.PhaseUninstallBlockedByServer;
				job.AddLog("uninstall blocked: 3D server may still be running");
				OpenDock();
				ScheduleDockRebuild();
				return;
			}
			job.uninstalling = true;
			job.uninstallBatStarted = false;
			job.uninstallDeleteState = 0;
			job.launchDetached = false;
			job.extracted = false;
			job.launchUnscaledStart = Time.realtimeSinceStartup;
			job.phase = DownloadManager2InstallSignals.PhaseUninstalling;
			if(job.cmdPid != 0 || job.ownedPids.Count > 0){
				ClearOwnedProcess(job);
				FlushStdoutRemainder(job);
				TryDeleteSessionLog(job);
			}
			CancelAllMirrorDownloads(job);
			Interlocked.Increment(ref job.extractGen);
			job.extractState = 0;
			string packAbs = AbsoluteExtractForJob(job);
			string bat = DownloadManager2Pack.FindUninstallBatFromExtract(packAbs);
			if(!string.IsNullOrEmpty(bat)
			   && !string.IsNullOrEmpty(packAbs)
			   && DownloadManager2Paths.StaysUnderDirectory(packAbs, bat)){
				uint pid = DownloadManager2Launch.StartEntryBat(bat, job.showCommandWindow, out string logPath);
				if(pid != 0){
					RememberOwnedRoot(job, pid);
					job.uninstallBatStarted = true;
					job.launchIsSpz = false;
					job.launchIsGradio = false;
					job.stdoutLogPath = logPath;
					job.stdoutReadOffset = 0;
					job.stdoutRemainder = ""; job.stdoutEndedWithCr = false;
					job.lastStdoutUnscaled = Time.realtimeSinceStartup;
					job.nextPidProbeUnscaled = Time.realtimeSinceStartup + 0.35f;
					job.AddLog("uninstall bat " + bat);
					OpenDock();
					ScheduleDockRebuild();
					return;
				}
				job.AddLog("uninstall bat did not start; removing folder");
			}
			FinishUninstallFolderRoute(job);
		}

		void FinishUninstallFolderRoute(DownloadManager2Job job){
			if(job == null){ return; }
			if(job.uninstallDeleteState != 0){ return; }
			// An unzip worker may still be writing into this folder (abandoned workers exit only at their next
			// entry check). Deleting now lets that worker recreate the pack folder right after. Update() retries.
			if(Volatile.Read(ref job.extractWorkersRunning) > 0){ return; }
			if(job.cmdPid != 0 || job.ownedPids.Count > 0){
				ClearOwnedProcess(job);
			}
			FlushStdoutRemainder(job);
			TryDeleteSessionLog(job);
			string abs = AbsoluteExtractForJob(job);
			string app = AppFolder();
			// TRELLIS.2: keep the ~14 GB model cache out of the pack before it is deleted (restored after reinstall).
			// The family is only set on extract, so after a hub restart it can be Unknown here. Detect it from the folder.
			if(job.family == DownloadManager2PackFamily.Unknown){
				job.family = DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(abs));
			}
			var familyKeep = job.family;
			string packLeaf = string.IsNullOrEmpty(abs) ? null : Path.GetFileName(abs.TrimEnd('/', '\\'));
			job.uninstallDeleteState = 1;
			job.phase = DownloadManager2InstallSignals.PhaseUninstalling;
			ThreadPool.QueueUserWorkItem(_ => {
				// cmd /c may exit while portable python is reparented (R4.6). Kill by image-under-pack,
				// then stash models, then delete. Port-kill is still forbidden (R4.7).
				bool gone = false;
				try {
					try { DownloadManager2Launch.StopProcessesWithImageUnder(abs); } catch { }
					for(int i = 0; i < 10; i++){
						if(i == 0){
							try { Thread.Sleep(200); } catch { }
						} else {
							try { DownloadManager2Launch.StopProcessesWithImageUnder(abs); } catch { }
							try { Thread.Sleep(400); } catch { }
						}
						if(familyKeep == DownloadManager2PackFamily.Trellis2){
							string packRootKeep = DownloadManager2Paths.ResolvePackRoot(abs);
							if(!string.IsNullOrEmpty(packRootKeep)){
								try {
									string stashNote;
									DownloadManager2ModelCache.Stash(packRootKeep, app, packLeaf, out stashNote);
								} catch (Exception e) {
									UnityEngine.Debug.LogWarning("[DM2] TRELLIS.2 model cache not kept: " + e.Message);
								}
							}
						}
						gone = DownloadManager2Paths.TryDeleteExtractTree(abs, app);
						if(gone){ break; }
					}
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[DM2] uninstall folder worker: " + e.Message);
				} finally {
					job.uninstallDeleteState = gone ? 2 : 3;
				}
			});
			OpenDock();
			ScheduleDockRebuild();
		}

		void ApplyUninstallDeleteResult(DownloadManager2Job job){
			if(job == null){ return; }
			int state = job.uninstallDeleteState;
			if(state < 2){ return; }
			if(state == 3){
				// The folder could not be deleted (for example a running server holds its files). Put a stashed
				// model cache back into the pack, so the pack is not left without its models. Restore is a no-op
				// when nothing was stashed.
				try {
					string absFail = AbsoluteExtractForJob(job);
					string rootFail = DownloadManager2Paths.ResolvePackRoot(absFail);
					if(!string.IsNullOrEmpty(rootFail)){
						DownloadManager2ModelCache.Restore(rootFail, AppFolder(), Path.GetFileName(absFail.TrimEnd('/', '\\')), out _);
					}
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[DM2] TRELLIS.2 model cache not put back after failed uninstall: " + e.Message);
				}
			}
			job.extracted = false;
			job.family = DownloadManager2PackFamily.Unknown;
			job.uninstallBatStarted = false;
			job.sawInstallFailContinued = false;
			job.listenPortBusyAtLaunch = false;
			job.cachedListenOk = false;
			job.launchDetached = false;
			job.firstLaunch = true;
			job.lastProgress = 0f;
			job.fileBytes.Clear();
			job.sawInstallerMeter = false;
			job.pendingFileLabel = null;
			job.announcedFileCount = 0;
			job.expectedTotalMB = 0;
			job.modelsFolderBytesAtStart = -1;
			job.nextModelsSampleUnscaled = 0f;
			DownloadManager2InstallSignals.ClearPipIndexState(job);
			job.extractState = 0;
			job.log.Clear();
			job.uninstalling = false;
			job.uninstallDeleteState = 0;
			if(state == 2){
				job.phase = DownloadManager2InstallSignals.PhaseUninstalled;
				Interlocked.Increment(ref job.extractGen);
				_jobs.Remove(job.extract_path);
				OpenDock();
				ScheduleDockRebuild();
				return;
			}
			job.phase = "failed: uninstall folder still on disk";
			OpenDock();
			ScheduleDockRebuild();
		}

		public void LaunchBat(string extract_path, DownloadManager2BatOption opt){
			if(opt == null || !opt.Enabled){ return; }
			if(!_jobs.TryGet(extract_path, out var job)){ return; }
			if(JobBlocksCatalogGet(job)
			   || job.phase == DownloadManager2InstallSignals.PhaseUninstalled){
				return;
			}
			string packAbs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(packAbs)
			   || !DownloadManager2Paths.StaysUnderDirectory(packAbs, opt.resolvedPath)){
				job.phase = "failed: bat outside pack folder";
				ScheduleDockRebuild();
				return;
			}
			if(JobBlocksNewLaunch(job)){
				OpenDock();
				return;
			}
			// R4.0.5: TRELLIS.2 how-to breaks on '&' in the pack path. Refuse before cmd /c.
			if(packAbs.IndexOf('&') >= 0){
				job.phase = "failed: ampersand in folder path";
				job.AddLog("pack path contains & - rename the folder without &");
				ScheduleDockRebuild();
				return;
			}
			if(packAbs.Length > 240){
				job.AddLog("warning: pack path is long (" + packAbs.Length + " chars); Windows may fail");
			}
			DownloadManager2Pack.ClassifyLaunchBat(opt.resolvedPath, out bool fileSpz, out bool fileGradio);
			bool isGradio = opt.isGradio || fileGradio;
			bool isSpz = (opt.isSpz || fileSpz) && !isGradio;
			int warnPort = DownloadManager2Pack.ListenPort(job.family, isSpz, isGradio);
			job.listenPortBusyAtLaunch = warnPort > 0
				&& DownloadManager2Launch.IsPortListening("127.0.0.1", warnPort);
			job.cachedListenOk = false;
			if(job.listenPortBusyAtLaunch){
				job.phase = isSpz
					? "failed: 7960 already in use"
					: ("failed: " + warnPort + " already in use (Forge clash if 7860)");
				job.AddLog("port " + warnPort + " already in use");
				ScheduleDockRebuild();
				if(isSpz){ return; }
			}
			// Every pack pip-installs. Ignore a machine pip.ini (NVIDIA extra index) so Hunyuan / Trellis / TRELLIS.2
			// do not stall on an index that does not resolve here. Family only labels how-to buttons.
			uint pid = DownloadManager2Launch.StartEntryBat(opt.resolvedPath, job.showCommandWindow, true, out string logPath);
			if(pid == 0){
				job.phase = DownloadManager2InstallSignals.PhaseFailed;
				ScheduleDockRebuild();
				return;
			}
			RememberOwnedRoot(job, pid);
			job.launchIsSpz = isSpz;
			job.launchIsGradio = isGradio;
			job.sawInstallFailContinued = false;
			job.sawServerStarting = false;
			job.launchUnscaledStart = Time.realtimeSinceStartup;
			job.stdoutLogPath = logPath;
			job.stdoutReadOffset = 0;
			job.stdoutRemainder = ""; job.stdoutEndedWithCr = false;
			job.lastStdoutUnscaled = Time.realtimeSinceStartup;
			job.nextPidProbeUnscaled = Time.realtimeSinceStartup + 0.35f;
			job.log.Clear();
			job.fileBytes.Clear();
			job.sawInstallerMeter = false;
			job.lastProgress = 0f;
			job.pendingFileLabel = null;
			job.announcedFileCount = 0;
			job.expectedTotalMB = 0;
			job.modelsFolderBytesAtStart = -1;
			job.nextModelsSampleUnscaled = 0f;
			DownloadManager2InstallSignals.ClearPipIndexState(job);
			job.phase = DownloadManager2InstallSignals.PhaseLaunching;
			job.AddLog("starting");
			if(!job.showCommandWindow){
				DownloadManager2Launch.SetTrackedWindowsVisible(job.ownedPids, false);
			}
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
					// Download meters use bare \r updates; treat them as line ends so progress is live.
					for(int i = 0; i < chunk.Length; i++){
						if(chunk[i] != '\n' && chunk[i] != '\r'){ continue; }
						// CRLF is one line break: the \n right after a \r was already handled, so skip it (no blank line).
						bool lfAfterCr = chunk[i] == '\n' && (i == 0 ? job.stdoutEndedWithCr : chunk[i - 1] == '\r');
						if(lfAfterCr){ start = i + 1; continue; }
						string line = chunk.Substring(start, i - start).TrimEnd('\r');
						start = i + 1;
						ApplyStdoutLine(job, line, nowUnscaled, addToLog: true);
					}
					job.stdoutEndedWithCr = n > 0 && buf[n - 1] == (byte)'\r';
					job.stdoutRemainder = start < chunk.Length ? chunk.Substring(start) : "";
					if(job.stdoutRemainder.Length > 32768){
						job.stdoutRemainder = job.stdoutRemainder.Substring(job.stdoutRemainder.Length - 32768);
					}
					// The current \r meter sits in remainder until the next \r. Apply it so the dock
					// shows this tick's percent instead of the previous one (or 100% after a dump).
					if(!string.IsNullOrEmpty(job.stdoutRemainder)
					   && DownloadManager2InstallSignals.LineLooksLikeProgressMeter(job.stdoutRemainder)){
						ApplyStdoutLine(job, job.stdoutRemainder, nowUnscaled, addToLog: false);
					}
					// Only a finished line means the prompt was answered. Partial output keeps the prompt pending,
					// otherwise the same unanswered prompt re-reveals on every drain tick.
					if(start > 0){
						job.waitingForInput = false;
						// A finished line after the answer must not leave the old waiting label on the card.
						if(job.liveActivity == WaitingAnswerLabel){ job.liveActivity = "Working…"; }
					}
					// Prompt with no newline (choice / pause / set /p): reveal the console once so the user can answer.
					// Gate on a live process: the flush path also drains after exit, and a dead job must not reveal.
					if(JobHasOwnedProcess(job) && !job.showCommandWindow && !job.waitingForInput
					   && LooksLikePrompt(job.stdoutRemainder)){
						job.waitingForInput = true;
						job.showCommandWindow = true;
						job.AddLog("Waiting for your answer in the command window.");
						job.liveActivity = WaitingAnswerLabel;
						DownloadManager2Launch.SetTrackedWindowsVisible(job.ownedPids, true);
						if(job.cmdPid != 0){ DownloadManager2Launch.SetOwnedTreeWindowsVisible(job.cmdPid, true); }
						ScheduleDockRebuild();
					}
				}
			} catch { /* log still being written */ }
		}

		static bool LooksLikePrompt(string tail){
			if(string.IsNullOrEmpty(tail)){ return false; }
			string t = tail.TrimEnd();
			if(t.Length == 0){ return false; }
			return t.IndexOf("[Y,N]", StringComparison.OrdinalIgnoreCase) >= 0
			    || t.IndexOf("[Y/N]", StringComparison.OrdinalIgnoreCase) >= 0
			    || t.IndexOf("(y/n)", StringComparison.OrdinalIgnoreCase) >= 0
			    || t.IndexOf("press any key", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		const float ModelsFolderSampleSeconds = 2f;

		/// <summary>
		/// Capture 20261127: HF weights printed names then went quiet while code/models grew ~13 GB.
		/// Folder growth is the byte meter; stdout silence is not a stall while that grows.
		/// </summary>
		void SampleModelsFolder(DownloadManager2Job job, float nowUnscaled){
			if(job == null || !job.modelsStepPrior || job.expectedTotalMB <= 0){ return; }
			if(nowUnscaled < job.nextModelsSampleUnscaled){ return; }
			job.nextModelsSampleUnscaled = nowUnscaled + ModelsFolderSampleSeconds;
			string abs = AbsoluteExtractForJob(job);
			string root = DownloadManager2Paths.ResolvePackRoot(abs);
			if(string.IsNullOrEmpty(root)){ return; }
			long bytes = DownloadManager2ModelCache.DirectoryBytesOrZero(
				DownloadManager2ModelCache.ModelsDir(root));
			if(job.modelsFolderBytesAtStart < 0){ job.modelsFolderBytesAtStart = bytes; }
			double grownMB = Math.Max(0d, (bytes - job.modelsFolderBytesAtStart) / 1048576d);
			if(!DownloadManager2InstallSignals.NoteModelsObservedMB(job, grownMB)){ return; }
			job.sawInstallerMeter = true;
			job.lastProgress = job.FileBytesFraction();
			job.lastStdoutUnscaled = nowUnscaled;
		}

		/// <summary>
		/// Capture heartbeat used free_disk while pack_mb was 0 (wrong pack root). During pip unpack
		/// stdout is quiet and meters are already 100%; a dropping free byte count is still activity.
		/// </summary>
		void SamplePackDriveFree(DownloadManager2Job job, float nowUnscaled){
			if(job == null || !job.pipUnpacking || job.modelsStepPrior){ return; }
			if(nowUnscaled < job.nextPackDriveSampleUnscaled){ return; }
			job.nextPackDriveSampleUnscaled = nowUnscaled + ModelsFolderSampleSeconds;
			string abs = AbsoluteExtractForJob(job);
			string root = DownloadManager2Paths.ResolvePackRoot(abs);
			if(string.IsNullOrEmpty(root)){ return; }
			long free;
			try {
				string drive = Path.GetPathRoot(root);
				if(string.IsNullOrEmpty(drive)){ return; }
				free = new DriveInfo(drive).AvailableFreeSpace;
			} catch { return; }
			if(job.packDriveFreeBytesAtSample >= 0
			   && free + 1048576L < job.packDriveFreeBytesAtSample){
				job.lastStdoutUnscaled = nowUnscaled;
			}
			job.packDriveFreeBytesAtSample = free;
		}

		static void EnsurePipLockTotal(DownloadManager2Job job){
			if(job == null || job.pipLockTotal > 1){ return; }
			string abs = DownloadManager2Paths.AbsoluteExtractPath(job.extract_path, AppFolder());
			int n = DownloadManager2InstallSignals.CountRequirementsLockEntries(abs);
			if(n > 1){ job.pipLockTotal = Math.Max(job.pipLockTotal, n); }
		}

		static void ApplyStdoutLine(DownloadManager2Job job, string line, float nowUnscaled, bool addToLog){
			if(job == null || string.IsNullOrWhiteSpace(line)){ return; }
			string s = line.Trim();
			// Hot path: install.py prints thousands of \r meters per file. Do not run banner/pip/fail
			// parsers on those, and do not treat whitespace-only \r ticks as "new output".
			bool fromMeter = DownloadManager2InstallSignals.TryParseFileBytes(s, out var fileName, out var doneMB, out var totalMB);
			bool fromIncomplete = !fromMeter
				&& DownloadManager2InstallSignals.TryParseIncompleteRead(s, out doneMB, out totalMB);
			if(fromMeter || fromIncomplete){
				if(job.modelsStepPrior && job.expectedTotalMB > 0){
					DownloadManager2InstallSignals.NoteModelsObservedMB(job, doneMB);
				} else {
					string parsed = string.IsNullOrEmpty(fileName) ? "file" : fileName;
					string key = DownloadManager2InstallSignals.ResolveFileKey(parsed, job.pendingFileLabel, totalMB);
					job.fileBytes[key] = new double[] { doneMB, totalMB };
				}
				job.sawInstallerMeter = true;
				job.lastProgress = job.FileBytesFraction();
				if(DownloadManager2InstallSignals.TryParseMeterSpeedMBps(s, out double mbps)){
					job.pipMeterMBps = mbps;
				}
				if(DownloadManager2InstallSignals.TryParseMeterEtaSeconds(s, out float etaS)){
					job.pipMeterEtaSeconds = etaS;
				}
				string activity = DownloadManager2InstallSignals.ActivityFromLine(s);
				if(activity != null){ job.liveActivity = activity; }
				job.lastStdoutUnscaled = nowUnscaled;
				if(fromIncomplete){
					job.sawInstallFailContinued = DownloadManager2InstallSignals.NextSawInstallFailContinued(
						job.sawInstallFailContinued, s);
				}
				return;
			}
			// Hunyuan / Trellis 1 / git-lfs often print `45%|` or `Receiving objects: 45%` with no x/y MB.
			// Do not clobber a real byte total, and still pick up "Fetching 18 files".
			if(!job.HasFileBytes
			   && DownloadManager2InstallSignals.TryParseProgressPercent(s, out int loosePct)){
				job.sawInstallerMeter = true;
				job.lastProgress = Mathf.Min(0.999f, loosePct / 100f);
				string activity = DownloadManager2InstallSignals.ActivityFromLine(s);
				if(activity != null){ job.liveActivity = activity; }
				if(DownloadManager2InstallSignals.TryParseAnnouncedFileCount(s, out int looseCount)){
					job.announcedFileCount = Math.Max(job.announcedFileCount, looseCount);
				}
				job.lastStdoutUnscaled = nowUnscaled;
				return;
			}
			if(addToLog){ job.AddLog(s); }
			if(DownloadManager2InstallSignals.TryParseRequirementsLockLine(s, out int lockLine)){
				DownloadManager2InstallSignals.NotePipLockLine(job, lockLine, nowUnscaled);
				EnsurePipLockTotal(job);
			}
			if(DownloadManager2InstallSignals.TryParseInstallingCollected(s, out _)){
				DownloadManager2InstallSignals.NotePipUnpacking(job);
			}
			if(DownloadManager2InstallSignals.TryParseSuccessfullyInstalled(s, out _)){
				DownloadManager2InstallSignals.CompleteInstalledPackages(job, s);
			}
			if(DownloadManager2InstallSignals.TryParseDownloadBanner(s, out string banner)){
				job.pendingFileLabel = banner;
			}
			if(DownloadManager2InstallSignals.TryParseHfWeightName(s, out string weightName)){
				job.pendingFileLabel = weightName;
			}
			string step = DownloadManager2InstallSignals.ActivityFromLine(s);
			if(step != null){ job.liveActivity = step; }
			if(DownloadManager2InstallSignals.TryParseAnnouncedFileCount(s, out int announcedCount)){
				job.announcedFileCount = Math.Max(job.announcedFileCount, announcedCount);
			}
			if(DownloadManager2InstallSignals.TryParseExpectedTotalMB(s, out double expectedMB)){
				DownloadManager2InstallSignals.BeginModelsStep(job, expectedMB);
			}
			if(DownloadManager2InstallSignals.LooksLikeModelsReady(s)){
				DownloadManager2InstallSignals.CompleteModelsStep(job);
			}
			if(!job.modelsStepPrior
			   && DownloadManager2InstallSignals.TryParseStatedFileSizeMB(s, out double statedMB)
			   && !string.IsNullOrEmpty(job.pendingFileLabel)
			   && !job.fileBytes.ContainsKey(job.pendingFileLabel)){
				bool listing = DownloadManager2InstallSignals.NotePipWheelBanner(job, nowUnscaled);
				job.fileBytes[job.pendingFileLabel] = listing
					? new double[] { statedMB, statedMB }
					: new double[] { 0, statedMB };
				if(!listing){ job.sawInstallerMeter = true; }
				job.lastProgress = job.FileBytesFraction();
			}
			job.lastStdoutUnscaled = nowUnscaled;
			job.sawInstallFailContinued = DownloadManager2InstallSignals.NextSawInstallFailContinued(
				job.sawInstallFailContinued, s);
			if(DownloadManager2InstallSignals.LooksLikeServerRunning(s)){
				job.sawServerStarting = true;
			}
		}

		void FlushStdoutRemainder(DownloadManager2Job job){
			if(job == null){ return; }
			DrainStdoutLog(job, Time.realtimeSinceStartup);
			if(string.IsNullOrEmpty(job.stdoutRemainder)){ return; }
			string leftover = job.stdoutRemainder.Trim();
			job.stdoutRemainder = ""; job.stdoutEndedWithCr = false;
			if(string.IsNullOrEmpty(leftover)){ return; }
			ApplyStdoutLine(job, leftover, Time.realtimeSinceStartup, addToLog: true);
		}

		static void RememberOwnedRoot(DownloadManager2Job job, uint pid){
			if(job != null){ job.waitingForInput = false; job.liveActivity = "Starting…"; }
			if(job == null){ return; }
			job.cmdPid = pid;
			job.ownedPids.Clear();
			job.launchDetached = false;
			if(pid != 0){ job.ownedPids.Add(pid); }
		}

		static void ClearOwnedProcess(DownloadManager2Job job){
			if(job == null){ return; }
			DownloadManager2Launch.StopTrackedProcesses(job.ownedPids);
			if(job.cmdPid != 0){ DownloadManager2Launch.StopOwnedTree(job.cmdPid); }
			job.cmdPid = 0;
			job.ownedPids.Clear();
			job.launchDetached = false;
		}

		/// <summary>True when this job's own server port (SPZ 7960 or the family's browser port) is bound on loopback.</summary>
		static bool ServerPortBound(DownloadManager2Job job){
			if(job == null || (!job.launchIsSpz && !job.launchIsGradio)){ return false; }
			int port = DownloadManager2Pack.ListenPort(job.family, job.launchIsSpz, job.launchIsGradio);
			return port > 0 && DownloadManager2Launch.IsPortListening("127.0.0.1", port);
		}

		static float PidProbeInterval(DownloadManager2Job job, float now){
			if(job == null || job.launchUnscaledStart < 0f){ return 2f; }
			return (now - job.launchUnscaledStart) < 12f ? 0.4f : 2f;
		}

		/// <returns>true when every tracked PID has exited.</returns>
		static bool ProbeOwnedProcess(DownloadManager2Job job, float now){
			if(job == null){ return false; }
			if(job.cmdPid == 0 && job.ownedPids.Count == 0){ return false; }
			if(now < job.nextPidProbeUnscaled){ return false; }
			job.nextPidProbeUnscaled = now + PidProbeInterval(job, now);
			DownloadManager2Launch.RefreshOwnedTree(job.cmdPid, job.ownedPids);
			uint live = DownloadManager2Launch.FirstLivePid(job.ownedPids);
			if(live == 0){
				job.cmdPid = 0;
				job.ownedPids.Clear();
				return true;
			}
			job.cmdPid = live;
			if(!job.showCommandWindow){
				DownloadManager2Launch.SetTrackedWindowsVisible(job.ownedPids, false);
			}
			RefreshListenCache(job);
			return false;
		}

		static void RefreshListenCache(DownloadManager2Job job){
			if(job == null){ return; }
			DownloadManager2InstallSignals.NoteListenPortBound(job, ServerPortBound(job));
			if(job.launchIsSpz){
				job.cachedListenOk = Connection_MGR.is_3d_connected;
				return;
			}
			if(!job.launchIsGradio || job.listenPortBusyAtLaunch){
				job.cachedListenOk = false;
				return;
			}
			int port = DownloadManager2Pack.ListenPort(job.family, false, true);
			job.cachedListenOk = port > 0
				&& DownloadManager2Launch.IsPortListening("127.0.0.1", port);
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

		void ApplyExtractWorkerResult(DownloadManager2Job job){
			if(job == null || job.extractState < 2){ return; }
			int state = job.extractState;
			job.extractState = 0;
			if(JobBlocksCatalogGet(job)
			   || job.phase == DownloadManager2InstallSignals.PhaseUninstalled
			   || job.phase == DownloadManager2InstallSignals.PhaseCancelled
			   || (!string.IsNullOrEmpty(job.phase)
			       && job.phase.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0)){
				return;
			}
			if(state == 2){
				job.extracted = true;
				job.lastProgress = 1f;
				string abs = AbsoluteExtractForJob(job);
				job.family = DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(abs));
				// TRELLIS.2: put a kept model cache back before the install bat runs, so install.py finds it on disk.
				if(job.family == DownloadManager2PackFamily.Trellis2){
					string packRootRestore = DownloadManager2Paths.ResolvePackRoot(abs);
					if(!string.IsNullOrEmpty(packRootRestore)){
						try {
							DownloadManager2ModelCache.Restore(packRootRestore, AppFolder(), Path.GetFileName(abs.TrimEnd('/', '\\')), out _);
						} catch (Exception e) {
							// Keep the stash in place; a failed restore must not fail the extract.
							UnityEngine.Debug.LogWarning("[DM2] TRELLIS.2 model cache not restored: " + e.Message);
						}
					}
				}
				if(JobExtractMaySetPhase(job)){ job.phase = "idle"; }
				ScheduleDockRebuild();
				return;
			}
			if(!string.IsNullOrEmpty(job.extractError)
			   && job.extractError.IndexOf("already extracted", StringComparison.OrdinalIgnoreCase) >= 0){
				job.extracted = true;
				if(JobExtractMaySetPhase(job)){ job.phase = "idle"; }
				ScheduleDockRebuild();
				return;
			}
			job.nextExtractUnscaled = Time.realtimeSinceStartup + 2f;
			if(JobExtractMaySetPhase(job)){
				job.phase = "failed: " + (job.extractError ?? "extract");
			}
			ScheduleDockRebuild();
		}

		void TryExtractIfZipLanded(DownloadManager2Job job){
			if(job == null || job.extracted || JobBlocksCatalogGet(job)){ return; }
			if(job.phase == DownloadManager2InstallSignals.PhaseUninstalled){ return; }
			if(JobLaunchOwnsPhase(job)){ return; }
			if(job.phase == DownloadManager2InstallSignals.PhaseCancelled){ return; }
			if(job.phase == DownloadManager2InstallSignals.PhaseFailed
			   || (!string.IsNullOrEmpty(job.phase)
			       && job.phase.StartsWith("failed", StringComparison.OrdinalIgnoreCase))){
				return;
			}
			if(job.extractState == 1){
				job.phase = "extracting";
				return;
			}
			if(job.extractState >= 2){
				ApplyExtractWorkerResult(job);
				return;
			}
			if(Time.realtimeSinceStartup < job.nextExtractUnscaled){ return; }
			string abs = AbsoluteExtractForJob(job);
			if(string.IsNullOrEmpty(abs) || string.IsNullOrEmpty(job.zip_name)){ return; }
			string zipPath = DownloadManager2Paths.ResolveExistingZip(job.extract_path, job.zip_name, AppFolder());
			// Multi-file packages (x.zip.001… or x.z01… + x.zip) land as several files; the zip_name alone is not the archive.
			string[] splitParts = DownloadManager2Paths.FindSplitZipParts(abs, job.zip_name);
			if(splitParts == null){
				if(string.IsNullOrEmpty(zipPath) || !File.Exists(zipPath)){ return; }
				// A lone .001 (or similar) is not a zip yet — wait for the rest. Do not fail-closed.
				if(DownloadManager2Paths.IsSplitVolumeFileName(job.zip_name)
				   && !DownloadManager2Paths.ZipLooksReadable(zipPath)){
					return;
				}
			}
			if(Download_MGR.instance != null && !string.IsNullOrEmpty(job.activeMirrorUrl)
			   && Download_MGR.instance.IsDownloading(job.activeMirrorUrl)){
				return;
			}
			job.phase = "extracting";
			job.extractError = null;
			job.extractState = 1;
			// Fresh feed per unzip run: a stale worker from a cancelled run writes only into its own orphaned feed.
			var feedCopy = new DownloadManager2UnpackFeed();
			job.unpackFeed = feedCopy;
			string zipCopy = splitParts != null ? splitParts[splitParts.Length - 1] : zipPath;
			string[] partsCopy = splitParts;
			string absCopy = abs;
			string appCopy = AppFolder();
			int gen = job.extractGen;
			Interlocked.Increment(ref job.extractWorkersRunning);
			ThreadPool.QueueUserWorkItem(_ => {
				string joinedTemp = null;
				try {
					if(ExtractWorkerAbandoned(job, gen, absCopy, appCopy)){ return; }
					string sourceZip = zipCopy;
					if(partsCopy != null){
						feedCopy.Note("Joining split parts…");
						joinedTemp = Path.Combine(Path.GetTempPath(), "spz-joined-" + Guid.NewGuid().ToString("N") + ".zip");
						if(!DownloadManager2Paths.JoinSplitZipParts(partsCopy, joinedTemp)){
							job.extractError = "could not join split archive parts";
							job.extractState = 3;
							return;
						}
						sourceZip = joinedTemp;
					}
					if(!DownloadManager2Paths.ZipEntriesStayUnder(sourceZip, absCopy)){
						if(ExtractWorkerAbandoned(job, gen, absCopy, appCopy)){ return; }
						job.extractError = "zip not extractable";
						job.extractState = 3;
						return;
					}
					Directory.CreateDirectory(absCopy);
					if(ExtractWorkerAbandoned(job, gen, absCopy, appCopy)){ return; }
					bool finished = DownloadManager2Unpack.ExtractWithFeed(
						sourceZip, absCopy, feedCopy,
						() => ExtractWorkerAbandoned(job, gen, absCopy, appCopy));
					if(!finished){ return; }
					if(ExtractWorkerAbandoned(job, gen, absCopy, appCopy)){ return; }
					if(partsCopy != null){
						foreach(var p in partsCopy){ try { if(File.Exists(p)){ File.Delete(p); } } catch { } }
					} else if(File.Exists(zipCopy)){ File.Delete(zipCopy); }
					job.extractState = 2;
				} catch (Exception e) {
					if(ExtractWorkerAbandoned(job, gen, absCopy, appCopy)){ return; }
					if(partsCopy == null && !File.Exists(zipCopy) && Directory.Exists(absCopy)
					   && DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(absCopy))
					      != DownloadManager2PackFamily.Unknown){
						job.extractError = "already extracted";
						job.extractState = 2;
						return;
					}
					job.extractError = e.Message;
					job.extractState = 3;
				} finally {
					Interlocked.Decrement(ref job.extractWorkersRunning);
					if(joinedTemp != null){ try { if(File.Exists(joinedTemp)){ File.Delete(joinedTemp); } } catch { } }
				}
			});
		}

		static bool ExtractWorkerAbandoned(
			DownloadManager2Job job,
			int gen,
			string absCopy,
			string appCopy
		){
			if(job == null){ return true; }
			bool stale = gen != job.extractGen;
			bool uninstallLive = JobBlocksCatalogGet(job);
			bool dropped = job.phase == DownloadManager2InstallSignals.PhaseUninstalled;
			if(!stale && !uninstallLive && !dropped){ return false; }
			if(uninstallLive){
				DownloadManager2Paths.TryDeleteExtractTree(absCopy, appCopy);
			}
			return true;
		}

		void ScheduleDockRebuild(){
			if(_dock == null || !_dock.isActiveAndEnabled){ return; }
			if(_busyRebuild){
				_rebuildQueued = true;
				return;
			}
			_busyRebuild = true;
			_rebuildQueued = false;
			StartCoroutine(RebuildSoon());
		}

		IEnumerator RebuildSoon(){
			yield return null;
			if(this != null && _dock != null && _dock.isActiveAndEnabled){
				_dock.RebuildJobCards();
			}
			_busyRebuild = false;
			if(this != null && _rebuildQueued){
				_rebuildQueued = false;
				ScheduleDockRebuild();
			}
		}

		void Update(){
			float now = Time.realtimeSinceStartup;
			bool needUi = false;
			var snapshot = new List<DownloadManager2Job>(_jobs.AllJobs);
			for(int i = 0; i < snapshot.Count; i++){
				var job = snapshot[i];
				if(job.uninstalling){
					if(job.uninstallDeleteState >= 2){
						ApplyUninstallDeleteResult(job);
						continue;
					}
					if(job.uninstallDeleteState == 1){ continue; }
					if(job.cmdPid != 0 || job.ownedPids.Count > 0){
						// Vendor uninstall that hangs (pause prompt, stuck installer): stop it after 15 min and remove the folder.
						const float uninstallBatCeilingSeconds = 900f;
						if(job.uninstallBatStarted && now - job.launchUnscaledStart >= uninstallBatCeilingSeconds){
							job.AddLog("uninstall bat ran past 15 minutes; stopping it and removing the folder");
							StopLaunch(job.extract_path);
							continue;
						}
						DrainStdoutLog(job, now);
						if(ProbeOwnedProcess(job, now) && job.uninstallBatStarted){
							FinishUninstallFolderRoute(job);
						}
					} else if(job.uninstallBatStarted){
						FinishUninstallFolderRoute(job);
					} else if(now - job.launchUnscaledStart >= 2f){
						FinishUninstallFolderRoute(job);
					}
					int uninstallStop = StopUiMode(job);
					if(uninstallStop != job.lastStopUiMode){
						job.lastStopUiMode = uninstallStop;
						needUi = true;
					}
					if(job.phase != job.lastUiPhase){
						job.lastUiPhase = job.phase;
						needUi = true;
					}
					continue;
				}
				bool cancelled = job.phase == DownloadManager2InstallSignals.PhaseCancelled;
				bool downloading = !cancelled
					&& !string.IsNullOrEmpty(job.activeMirrorUrl)
					&& Download_MGR.instance != null
					&& Download_MGR.instance.IsDownloading(job.activeMirrorUrl);
				if(cancelled){
					/* dock Cancel wins over GET fail sentinel and extract */
				} else if(JobLaunchOwnsPhase(job)){
					/* launch owns phase; do not let GET/extract overwrite Starting… / Ready */
				} else if(downloading){
					job.phase = job.lastProgress < 0f
						? DownloadManager2InstallSignals.PhaseFailed
						: "downloading";
				} else {
					TryExtractIfZipLanded(job);
				}

				if(JobHasOwnedProcess(job) || job.launchDetached){
					SampleModelsFolder(job, now);
					SamplePackDriveFree(job, now);
					if(JobHasOwnedProcess(job)){
						DrainStdoutLog(job, now);
						if(ProbeOwnedProcess(job, now)){
							FlushStdoutRemainder(job);
							bool keepLivePhase =
								job.phase == DownloadManager2InstallSignals.PhaseCancelled
								|| job.phase == DownloadManager2InstallSignals.PhaseReady
								|| job.phase == DownloadManager2InstallSignals.PhaseBrowserReady;
							// Detach only when the log showed the server actually starting (a server
							// spawned outside the cmd tree). Otherwise the launcher exited before any
							// server came up: a dead install must fail now, not hold the job busy for hours.
							// Server evidence = a start line in the log OR the server's own port already bound.
							// The port check works for every pack, including SPZ servers that run
							// uvicorn at log_level=warning and never print "Uvicorn running".
							if(!keepLivePhase && (job.launchIsSpz || job.launchIsGradio)
							   && !job.listenPortBusyAtLaunch
							   && (job.sawServerStarting || ServerPortBound(job))){
								job.launchDetached = true;
								job.AddLog("launcher exited; waiting for server");
							} else {
								job.AddLog("process exited");
								if(!keepLivePhase){
									if(job.listenPortBusyAtLaunch){
										// Our bat could not bind: another app owns the port. Do not wait an hour.
										job.phase = "failed: port already in use";
										job.launchDetached = false;
									} else if(job.launchIsSpz){
										// Launcher gone and nothing detached: the 3D server is either already up
										// (Ready) or never came up (Failed). Never leave a waiting/installing phase
										// behind, because JobBlocksNewLaunch would keep the bat buttons disabled.
										job.phase = Connection_MGR.is_3d_connected
											? DownloadManager2InstallSignals.PhaseReady
											: DownloadManager2InstallSignals.PhaseFailed;
										job.launchDetached = false;
									} else {
										job.phase = "idle";
									}
								}
							}
						}
					}
					if((JobHasOwnedProcess(job) || job.launchDetached)
					   && (job.launchIsSpz || job.launchIsGradio)){
						if(job.launchDetached){
							if(job.launchIsSpz || now >= _nextPortProbeUnscaled){
								if(!job.launchIsSpz){ _nextPortProbeUnscaled = now + 2f; }
								RefreshListenCache(job);
							}
						}
						bool listenOk = job.listenPortBusyAtLaunch
							? false
							: (job.launchIsSpz
								? Connection_MGR.is_3d_connected
								: job.cachedListenOk);
						float elapsed = now - job.launchUnscaledStart;
						job.silentForSeconds = job.lastStdoutUnscaled >= 0f ? now - job.lastStdoutUnscaled : 0f;
						bool stall = false;
						if(!job.launchDetached
						   && !job.showCommandWindow
						   && job.lastStdoutUnscaled >= 0f
						   && (now - job.lastStdoutUnscaled) >= 600f
						   && now >= _nextPortProbeUnscaled){
							_nextPortProbeUnscaled = now + 2f;
							int port = DownloadManager2Pack.ListenPort(
								job.family, job.launchIsSpz, job.launchIsGradio);
							stall = port > 0
								&& !DownloadManager2Launch.IsPortListening("127.0.0.1", port);
						}
						string next = DownloadManager2InstallSignals.NextLaunchPhase(
							listenOk,
							job.sawInstallFailContinued,
							job.phase == DownloadManager2InstallSignals.PhaseCancelled,
							elapsed,
							job.firstLaunch,
							stall,
							job.launchIsSpz);
						if(next == DownloadManager2InstallSignals.PhaseReady
						   || next == DownloadManager2InstallSignals.PhaseBrowserReady){
							job.firstLaunch = false;
							job.launchDetached = false;
						}
						if(next == DownloadManager2InstallSignals.PhaseFailed){
							job.launchDetached = false;
						}
						job.phase = next;
					}
				}
				if(job.extractState >= 2){
					ApplyExtractWorkerResult(job);
				}
				int stopMode = StopUiMode(job);
				if(stopMode != job.lastStopUiMode){
					job.lastStopUiMode = stopMode;
					needUi = true;
				}
				if(job.phase != job.lastUiPhase){
					string prevPhase = job.lastUiPhase;
					job.lastUiPhase = job.phase;
					bool live = job.phase == "downloading" || job.phase == "extracting";
					bool wasLive = prevPhase == "downloading" || prevPhase == "extracting";
					if(!live && !wasLive){ needUi = true; }
					else if(!live && wasLive){ needUi = true; }
				}
			}
			if(needUi){ ScheduleDockRebuild(); }
			else if(_dock != null && _dock.isActiveAndEnabled){
				_dock.PumpLiveMeters();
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
