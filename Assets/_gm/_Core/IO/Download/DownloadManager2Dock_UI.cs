using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Floating dock (no fullscreen raycast). Authored plum/cream; Nomad via gated BoundChrome on this root.
	/// Spec R1.8 / R5 / R6. docs/specs/download-manager-2.
	/// </summary>
	public class DownloadManager2Dock_UI : MonoBehaviour {

		public const int CanvasSortUnderAddonModal = 32000;

		static readonly Color AuthoredPanel = new Color(0.22f, 0.14f, 0.28f, 0.96f);
		static readonly Color AuthoredTitle = new Color(0.78f, 0.72f, 0.92f, 1f);
		static readonly Color AuthoredBody = new Color(0.93f, 0.90f, 0.86f, 1f);
		static readonly Color AuthoredPill = new Color(0.93f, 0.86f, 0.74f, 1f);
		static readonly Color CatalogButtonText = new Color(0.21176471f, 0.21176471f, 0.21176471f, 1f);
		static readonly Color CatalogCloseFace = new Color(1f, 1f, 1f, 0.827451f);
		static readonly Color CatalogCloseGlyph = new Color(0.2668463f, 0.2668463f, 0.2668463f, 1f);
		const string CloseCrossName = "image (cross)";
		static Sprite s_catalogSlice;
		static Sprite s_catalogCross;
		static TMP_FontAsset s_catalogFont;
		static Material s_catalogFontMat;

		static DownloadManager2Dock_UI s_instance;
		const float JobsBarWidth = 12f;
		const string JobsBarName = "JobsBar";
		/// <summary>Toolbar strip — must not flex to fill the card (that turns CloseX into a tall cream column).</summary>
		const float TitleBarHeight = 40f;
		const float CloseBtnSize = 34f;
		const float TitleFontPt = 13f;
		const float UnpackListHeight = 110f;

		Canvas _canvas;
		RectTransform _card;
		Transform _jobsHost;
		TextMeshProUGUI _emptyTmp;
		readonly List<GameObject> _spawned = new List<GameObject>();
		readonly List<JobLiveBind> _live = new List<JobLiveBind>();

		// Overall row (all active jobs combined) + ETA. Samples are (realtime, overall01).
		const float OverallRowHeight = 20f;
		const float OverallWindowSeconds = 10f;
		const float ProjectionRefreshSeconds = 0.5f;
		float _projLo, _projMid, _projHi;
		float _projNextAt;
		RectTransform _overallFill;
		TextMeshProUGUI _overallLabel;
		readonly List<Vector2> _overallSamples = new List<Vector2>();
		// Byte-based ETA (pooled file set): samples are (realtime, doneMB). Used when backend files are known.
		// Window is longer than the percent window so the speed does not swing on one file change.
		const float ByteWindowSeconds = 60f;
		readonly List<Vector2> _byteSamples = new List<Vector2>();
		bool _etaUsesBytes;
		// Per-download (extract_path) progress samples (realtime, fraction) for the job's own time-left text.
		readonly Dictionary<string, List<Vector2>> _jobProgSamples = new Dictionary<string, List<Vector2>>(System.StringComparer.OrdinalIgnoreCase);
		// True when no backend total/count is known; the overall % is still a projection (labeled estimate).
		bool _totalUnknown;
		double _totalMidMB;
		float _totalNextAt;
		readonly Dictionary<string, bool> _actionsExpanded = new Dictionary<string, bool>();
		bool _rebuildingCards;
		/// <summary>True after the first Show while this canvas stayed visible (user drag is kept).</summary>
		bool _openedWhileVisible;

		sealed class JobLiveBind {
			public string extract_path;
			public TextMeshProUGUI phase;
			public TextMeshProUGUI pct;
			public TextMeshProUGUI unpackFiles;
			public RectTransform fill;
			/// <summary>Per-download time left, appended to the percent line (empty when not measurable).</summary>
			public string etaText = "";
		}

		public Canvas OverlayCanvas => _canvas;

		public static DownloadManager2Dock_UI Ensure(){
			ReapDuplicateCanvases();
			if(s_instance != null){
				s_instance.EnsureChrome();
				return s_instance;
			}

			var go = new GameObject("DownloadManager2_DockCanvas");
			go.hideFlags = HideFlags.DontSave;
			go.layer = 5;
			var dock = go.AddComponent<DownloadManager2Dock_UI>();
			s_instance = dock;
			dock.Build();
			return dock;
		}

		/// <summary>
		/// One overlay only. Download / Downloads / bat pills must not spawn a second canvas.
		/// Spec R1.8 — additive dock, not a stack of docks.
		/// </summary>
		static bool IsLiveSceneDock(DownloadManager2Dock_UI d){
			if(d == null){ return false; }
			var go = d.gameObject;
			if(go == null){ return false; }
			return go.scene.IsValid();
		}

		public static void HideSingleton(){
			if(s_instance != null){ s_instance.Hide(); }
		}

		/// <summary>
		/// True when the cursor is over the dock card (not the empty overlay canvas). Used so 3D
		/// dolly/orbit do not share the wheel with the job list when GraphicRaycaster misses this canvas.
		/// Spec R1.8. docs/specs/download-manager-2.
		/// </summary>
		public static bool IsPointerOverLiveCard(){
			if(!IsLiveSceneDock(s_instance)){ return false; }
			var d = s_instance;
			if(!d.isActiveAndEnabled){ return false; }
			if(d._canvas != null && !d._canvas.enabled){ return false; }
			if(d._card == null || !d._card.gameObject.activeInHierarchy){ return false; }
			return RectTransformUtility.RectangleContainsScreenPoint(
				d._card, KeyMousePenInput.cursorScreenPos(), null);
		}

		static void ReapDuplicateCanvases(){
			var all = Resources.FindObjectsOfTypeAll<DownloadManager2Dock_UI>();
			if(all == null || all.Length == 0){ return; }
			DownloadManager2Dock_UI keep = IsLiveSceneDock(s_instance) ? s_instance : null;
			if(keep == null){
				for(int i = 0; i < all.Length; i++){
					if(IsLiveSceneDock(all[i])){ keep = all[i]; break; }
				}
			}
			s_instance = keep;
			for(int i = 0; i < all.Length; i++){
				var d = all[i];
				if(!IsLiveSceneDock(d) || d == keep){ continue; }
				if(Application.isPlaying){ Destroy(d.gameObject); }
				else { DestroyImmediate(d.gameObject); }
			}
		}

		void EnsureChrome(){
			if(_canvas == null){ _canvas = GetComponent<Canvas>(); }
			if(_card == null){
				var t = transform.Find("DockCard");
				if(t != null){ _card = t as RectTransform; }
			}
			if(_card != null){
				if(_jobsHost == null){
					ResolveJobsHost();
				}
				if(_emptyTmp == null){
					var empty = _card.Find("Empty");
					if(empty != null){ _emptyTmp = empty.GetComponent<TextMeshProUGUI>(); }
				}
				EnsureDragHandle();
				EnsureViewportScrollSilo();
				return;
			}
			Build();
		}

		void Awake(){
			if(s_instance != null && s_instance != this){
				Destroy(gameObject);
				return;
			}
			s_instance = this;
			SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
		}

		void OnEnable(){
			EnsureViewportScrollSilo();
			EnsureDragHandle();
			ApplyThemeTokens();
		}

		void OnDestroy(){
			SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
			if(s_instance == this){ s_instance = null; }
			if(_card != null){
				SpzUiThemeOps.RestoreBoundChromeUnder(_card);
			}
		}

		void Update(){
			if(_canvas == null){ return; }
			bool hideForModal = AddonManager_UI.IsModalOpen;
			if(_canvas.enabled == hideForModal){
				_canvas.enabled = !hideForModal;
			}
		}

		public void Show(){
			EnsureChrome();
			var hub = DownloadManager2.instance;
			bool needsCards = !gameObject.activeSelf || _live.Count == 0;
			if(hub != null && _spawned.Count != hub.DialogueCount){ needsCards = true; }
			bool placeDefault = !_openedWhileVisible || !gameObject.activeSelf;
			gameObject.SetActive(true);
			if(_canvas != null){ _canvas.enabled = !AddonManager_UI.IsModalOpen; }
			if(placeDefault){ PlaceCardCentered(); }
			_openedWhileVisible = true;
			if(needsCards){ RebuildJobCards(); }
			else { PumpLiveMeters(); }
			ApplyThemeTokens();
		}

		public void Hide(){
			if(_canvas != null){ _canvas.enabled = false; }
			gameObject.SetActive(false);
			_openedWhileVisible = false;
		}

		/// <summary>
		/// Default open: card in the middle of the overlay so Download does not hide it in a corner.
		/// Spec R1.8. Drag still moves it while the dock stays open.
		/// </summary>
		void PlaceCardCentered(){
			if(_card == null){ return; }
			_card.anchorMin = new Vector2(0.5f, 0.5f);
			_card.anchorMax = new Vector2(0.5f, 0.5f);
			_card.pivot = new Vector2(0.5f, 0.5f);
			_card.anchoredPosition = Vector2.zero;
		}

		public void RebuildJobCards(){
			if(_rebuildingCards){ return; }
			_rebuildingCards = true;
			try {
				if(_jobsHost == null){ ResolveJobsHost(); }
				for(int i = 0; i < _spawned.Count; i++){
					if(_spawned[i] != null){ DestroyImmediate(_spawned[i]); }
				}
				_spawned.Clear();
				_live.Clear();
				// Samples belong to the cards being destroyed; drop them so removed jobs do not leak entries.
				_jobProgSamples.Clear();

				var hub = DownloadManager2.instance;
				if(hub != null && _jobsHost != null){
					foreach(var job in hub.Jobs.AllJobs){
						if(job == null){ continue; }
						if(job.phase == DownloadManager2InstallSignals.PhaseUninstalled){ continue; }
						_spawned.Add(SpawnJobCard(job));
						job.lastStopUiMode = DownloadManager2.StopUiMode(job);
					}
				}
				if(_spawned.Count == 0){
					if(_emptyTmp != null){
						_emptyTmp.gameObject.SetActive(true);
						_emptyTmp.text = "Nothing here yet. Open the 3D catalogue to download a generator.";
					}
					PruneFoldState();
					ApplyThemeTokens();
					return;
				}
				if(_emptyTmp != null){ _emptyTmp.gameObject.SetActive(false); }
				LayoutRebuilder.ForceRebuildLayoutImmediate(_jobsHost as RectTransform);
				ApplyThemeTokens();
				PruneFoldState();
			} finally {
				_rebuildingCards = false;
			}
		}

		void PruneFoldState(){
			if(_actionsExpanded.Count == 0){ return; }
			var keep = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
			for(int i = 0; i < _live.Count; i++){
				if(_live[i] != null && !string.IsNullOrEmpty(_live[i].extract_path)){
					keep.Add(_live[i].extract_path);
				}
			}
			if(keep.Count == 0){
				_actionsExpanded.Clear();
				return;
			}
			var drop = new List<string>();
			foreach(var key in _actionsExpanded.Keys){
				if(!keep.Contains(key)){ drop.Add(key); }
			}
			for(int i = 0; i < drop.Count; i++){
				_actionsExpanded.Remove(drop[i]);
			}
		}

		/// <summary>
		/// Per-frame meter/phase text. Does not Destroy/respawn cards (smooth GET stream).
		/// Spec R1: dock mirrors the same Download_MGR progress the row drives.
		/// </summary>
		public void PumpLiveMeters(){
			if(_rebuildingCards){ return; }
			var hub = DownloadManager2.instance;
			if(hub == null){ return; }
			if(_live.Count == 0 && hub.DialogueCount > 0){
				RebuildJobCards();
				return;
			}
			EnsureOverallRow();
			for(int i = 0; i < _live.Count; i++){
				var b = _live[i];
				if(b == null){ continue; }
				if(!hub.TryGetJob(b.extract_path, out var job) || job == null
				   || job.phase == DownloadManager2InstallSignals.PhaseUninstalled){
					RebuildJobCards();
					return;
				}
				b.etaText = JobEtaText(job);
				ApplyLive(b, job);
			}
			UpdateOverall(hub);
		}

		/// <summary>Creates the overall bar under the drag handle once; safe to call every pump.</summary>
		void EnsureOverallRow(){
			if(_card == null){ return; }
			var row = _card.Find("OverallProgress");
			if(row != null){
				var fillFound = row.Find("Fill") as RectTransform;
				var labelFound = row.Find("OverallLabel");
				var labelTmp = labelFound != null ? labelFound.GetComponent<TextMeshProUGUI>() : null;
				if(fillFound == null || labelTmp == null){
					Destroy(row.gameObject);
					row = null;
				} else {
					_overallFill = fillFound;
					_overallLabel = labelTmp;
				}
			}
			if(row == null){
				var go = new GameObject("OverallProgress", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
				go.layer = 5;
				go.transform.SetParent(_card, false);
				var bg = go.GetComponent<Image>();
				bg.color = new Color(0.10f, 0.08f, 0.14f, 0.9f);
				bg.raycastTarget = false;
				var le = go.GetComponent<LayoutElement>();
				le.minHeight = OverallRowHeight;
				le.preferredHeight = OverallRowHeight;
				le.flexibleWidth = 1f;

				var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
				fillGo.transform.SetParent(go.transform, false);
				var fillImg = fillGo.GetComponent<Image>();
				fillImg.color = AuthoredPill;
				fillImg.raycastTarget = false;
				var frt = fillGo.GetComponent<RectTransform>();
				frt.anchorMin = Vector2.zero;
				frt.anchorMax = new Vector2(0f, 1f);
				frt.offsetMin = Vector2.zero;
				frt.offsetMax = Vector2.zero;
				frt.pivot = new Vector2(0f, 0.5f);

				var label = MakeTmp(go.transform, "OverallLabel", "", 11f, AuthoredTitle, true);
				label.raycastTarget = false;
				label.enableWordWrapping = false;
				label.enableAutoSizing = false;
				label.overflowMode = TextOverflowModes.Ellipsis;
				label.alignment = TextAlignmentOptions.Center;
				var lrt = label.rectTransform;
				lrt.anchorMin = Vector2.zero;
				lrt.anchorMax = Vector2.one;
				lrt.offsetMin = Vector2.zero;
				lrt.offsetMax = Vector2.zero;

				_overallFill = frt;
				_overallLabel = label;
				row = go.transform;
			}
			var handle = _card.Find("DragHandle");
			if(handle != null){ row.SetSiblingIndex(handle.GetSiblingIndex() + 1); }
		}

		void UpdateOverall(DownloadManager2 hub){
			if(_overallFill == null || _overallLabel == null){ return; }
			float sum = 0f;
			int active = 0;      // jobs with work in flight
			int fileEntries = 0; // individual downloads: 1 per single-GET job, one per file for backend jobs
			for(int i = 0; i < _live.Count; i++){
				var b = _live[i];
				if(b == null || hub == null || !hub.TryGetJob(b.extract_path, out var job) || job == null){ continue; }
				if(DownloadManager2InstallSignals.ShowListenWaitUi(job)){
					continue;
				}
				if(job.phase == "extracting"){
					sum += 1f; active++; fileEntries += 1;
				}
				else if(job.phase == "downloading"){
					sum += job.HasFileBytes
						? job.FileBytesFraction()
						: (job.lastProgress < 0f ? 0f : Mathf.Clamp01(job.lastProgress));
					active++;
					fileEntries += job.HasFileBytes ? job.fileBytes.Count : 1;
				}
				else if(job.HasFileBytes && job.phase != "idle" && !job.phase.StartsWith("failed")){
					// Lockfile resolve: completed torch/dinov3 rows must not keep the bar at ~100%.
					sum += JobProgress01(job);
					active++;
					fileEntries += DownloadManager2InstallSignals.HasIncompleteFileBytes(job)
						? job.fileBytes.Count
						: 1;
				}
				else if(JobShowsInstallerProgress(job)){
					sum += JobProgress01(job);
					active++;
					fileEntries += 1;
				}
			}
			// Pool every backend file across jobs for one projection; announced totals add across jobs.
			var allFiles = new List<double[]>();
			int announcedSum = 0;
			bool announcedKnown = true;
			double expectedSum = 0;
			bool expectedKnown = true;
			for(int i = 0; i < _live.Count; i++){
				var b = _live[i];
				if(b == null || hub == null || !hub.TryGetJob(b.extract_path, out var j) || j == null){ continue; }
				if(DownloadManager2InstallSignals.ShowListenWaitUi(j)){ continue; }
				if(j.HasFileBytes
				   && (DownloadManager2InstallSignals.HasIncompleteFileBytes(j)
				       || DownloadManager2InstallSignals.PipLockProgress01(j) < 0f)){
					allFiles.AddRange(j.fileBytes.Values);
					// The backend's stated total (e.g. "~14GB total") is a prior only when every file-tracking job states one.
					if(j.expectedTotalMB > 0){ expectedSum += j.expectedTotalMB; }
					else { expectedKnown = false; }
					// Each job's announced count covers only its own files, so totals add across jobs.
					// If any job with files has no announced count, the pooled total is unknown.
					if(j.announcedFileCount > 0){ announcedSum += j.announcedFileCount; }
					else { announcedKnown = false; }
				}
			}
			int announced = announcedKnown ? announcedSum : 0;
			double expected = expectedKnown ? expectedSum : 0.0;
			// The overall bar is for multiple downloads: several jobs, several files, or a backend-announced count > 1.
			// A single GitHub zip stays hidden.
			bool showOverall = active > 1 || fileEntries > 1 || announced > 1;
			_overallFill.transform.parent.gameObject.SetActive(showOverall);
			if(!showOverall){
				_overallSamples.Clear();
				_byteSamples.Clear();
				_etaUsesBytes = false;
				return;
			}
			float overall = active > 0 ? Mathf.Clamp01(sum / active) : 0f;
			string overallHead = null;
			_totalUnknown = allFiles.Count > 0 && expected <= 0 && announced <= 0;
			if(allFiles.Count > 0){
				// Approximate is enough: projection (and ~14GB prior when present) even with no announced count.
				float nowT = Time.realtimeSinceStartup;
				if(nowT >= _projNextAt){
					DownloadProjection.Estimate(allFiles, announced, expected, allFiles.Count * 7919 + announced,
						out _projLo, out _projMid, out _projHi);
					_projNextAt = nowT + ProjectionRefreshSeconds;
				}
				overall = _projMid;
				double doneAllMB = 0;
				for(int i = 0; i < allFiles.Count; i++){ doneAllMB += allFiles[i][0]; }
				string gb = doneAllMB >= 100 ? $"{doneAllMB / 1024.0:0.0} GB" : $"{doneAllMB:0} MB";
				overallHead = _totalUnknown
					? $"~{overall * 100f:0}% · {gb} in (estimate)"
					: $"~{overall * 100f:0}% ({_projLo * 100f:0}–{_projHi * 100f:0}%) · {gb} in";
			}
			float now = Time.realtimeSinceStartup;
			if(allFiles.Count > 0){
				// Byte-based ETA: remaining = projected total - done, speed = recent bytes per second.
				// With no backend total the projection still samples unseen files, so the time left is an estimate;
				// only the overall percent stays unknown (see _totalUnknown above).
				double doneMB = 0;
				for(int i = 0; i < allFiles.Count; i++){ doneMB += allFiles[i][0]; }
				if(now >= _totalNextAt){
					double tLo, tHi;
					DownloadProjection.EstimateTotalMB(allFiles, announced, expected, allFiles.Count * 7919 + announced,
						out tLo, out _totalMidMB, out tHi);
					_totalNextAt = now + ProjectionRefreshSeconds;
				}
				_byteSamples.Add(new Vector2(now, (float)doneMB));
				_etaUsesBytes = true;
				TrimSlopeSamples(_byteSamples, now, ByteWindowSeconds);
			} else {
				_etaUsesBytes = false;
				_byteSamples.Clear();
			}
			_overallSamples.Add(new Vector2(now, overall));
			TrimSlopeSamples(_overallSamples, now, OverallWindowSeconds);
			_overallFill.anchorMax = new Vector2(overall, 1f);
			string head = overallHead ?? $"Overall {overall * 100f:0}%";
			// While no byte-based ETA exists (pip steps print no byte counts), show the current step instead of "estimating…".
			// With no total known, the slope-based ETA would be a guess: show the step, or say the total is unknown.
			string eta = EstimateEta(overall);
			if(eta == "estimating…"){
				string step = CurrentStepText(hub);
				if(!string.IsNullOrEmpty(step)){ eta = step; }
			}
			_overallLabel.text = $"{head}  ·  {active} active  ·  {eta}";
		}

		/// <summary>Remaining time from the sampler's projected total and the recent byte speed. Holds "estimating…" until the speed is steady.</summary>
		string EstimateEtaFromBytes(){
			if(_byteSamples.Count < 2){ return "estimating…"; }
			var first = _byteSamples[0];
			var last = _byteSamples[_byteSamples.Count - 1];
			float dt = last.x - first.x;
			float dMB = last.y - first.y;
			// Approximate is enough: one second of forward bytes is a usable slope.
			if(dt < 1f || dMB <= 0f){ return "estimating…"; }
			if(_totalMidMB <= 0.0){ return "estimating…"; }
			double remainingMB = _totalMidMB - last.y;
			if(remainingMB <= 0.0){ return "finishing"; }
			float speedMBps = dMB / dt;
			float secondsLeft = (float)(remainingMB / speedMBps);
			if(float.IsNaN(secondsLeft) || float.IsInfinity(secondsLeft) || secondsLeft < 0f){ return "estimating…"; }
			return "~" + FormatDuration(secondsLeft) + " left";
		}

		/// <summary>The latest step text from the first live job that has one (for example "Installing colorama…"), or null.</summary>
		string CurrentStepText(DownloadManager2 hub){
			if(hub == null){ return null; }
			for(int i = 0; i < _live.Count; i++){
				var b = _live[i];
				if(b == null || !hub.TryGetJob(b.extract_path, out var j) || j == null){ continue; }
				if(!string.IsNullOrEmpty(j.liveActivity)){ return j.liveActivity; }
			}
			return null;
		}

		string EstimateEta(float overall){
			if(_etaUsesBytes){ return EstimateEtaFromBytes(); }
			if(overall >= 1f){ return "finishing"; }
			if(_overallSamples.Count < 2){ return "estimating…"; }
			var first = _overallSamples[0];
			var last = _overallSamples[_overallSamples.Count - 1];
			if(!DownloadProjection.TryLinearSecondsLeft(first.x, first.y, last.x, last.y, overall, 0.5, out double secondsLeft)){
				return "estimating…";
			}
			return "~" + FormatDuration((float)secondsLeft) + " left";
		}

		/// <summary>
		/// Time left for one download from its own progress slope (single GET or one file). Empty until measurable.
		/// Shown on the job's percent line so every download has a time, not only the pooled overall row.
		/// </summary>
		string JobEtaText(DownloadManager2Job job){
			if(job == null || string.IsNullOrEmpty(job.extract_path)){ return ""; }
			string key = job.extract_path;
			if(DownloadManager2InstallSignals.ShowListenWaitUi(job)){
				_jobProgSamples.Remove(key);
				float elapsed = job.launchUnscaledStart >= 0f
					? Mathf.Max(0f, Time.realtimeSinceStartup - job.launchUnscaledStart)
					: 0f;
				return " · elapsed " + FormatDuration(elapsed);
			}
			if(job.pipUnpacking){
				_jobProgSamples.Remove(key);
				return " · unpacking…";
			}
			if(DownloadManager2InstallSignals.TryPipMeterSecondsLeft(job, out double meterLeft)){
				return " · ~" + FormatDuration((float)meterLeft) + " left";
			}
			if(DownloadManager2InstallSignals.TryPipLockSecondsLeft(job, Time.realtimeSinceStartup, out double lockLeft)
			   && !DownloadManager2InstallSignals.HasIncompleteFileBytes(job)){
				return " · ~" + FormatDuration((float)lockLeft) + " left";
			}
			bool live = JobShowsInstallerProgress(job);
			if(!live || (job.lastProgress < 0f && !job.HasFileBytes)){
				_jobProgSamples.Remove(key);
				return "";
			}
			float p = JobProgress01(job);
			float now = Time.realtimeSinceStartup;
			if(!_jobProgSamples.TryGetValue(key, out var samples)){
				samples = new List<Vector2>();
				_jobProgSamples[key] = samples;
			}
			samples.Add(new Vector2(now, p));
			TrimSlopeSamples(samples, now, OverallWindowSeconds);
			if(p >= 1f){ return " · finishing"; }
			if(samples.Count < 2){ return " · estimating…"; }
			var first = samples[0];
			var last = samples[samples.Count - 1];
			if(!DownloadProjection.TryLinearSecondsLeft(first.x, first.y, last.x, last.y, p, 0.5, out double secondsLeft)){
				return " · estimating…";
			}
			return " · ~" + FormatDuration((float)secondsLeft) + " left";
		}

		/// <summary>Human-readable time left, rounded up to whole seconds (e.g. 75 -> "1m 15s").</summary>
		public static string FormatDuration(float seconds){
			if(float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f){ return "…"; }
			if(seconds > 48f * 3600f){ return "2d+"; }
			int t = Mathf.CeilToInt(seconds);
			if(t >= 3600){ return $"{t / 3600}h {(t % 3600) / 60}m"; }
			if(t >= 60){ return $"{t / 60}m {t % 60:00}s"; }
			return $"{t}s";
		}

		static string LivePctLabel(DownloadManager2Job job){
			if(job == null){ return ""; }
			if(DownloadManager2InstallSignals.ShowListenWaitUi(job)){
				return job.HasFileBytes ? "Download done" : "Starting";
			}
			if(job.phase == "extracting"){ return ""; }
			if(JobShowsInstallerProgress(job)){
				string n = (JobProgress01(job) * 100f).ToString("0") + "%";
				return job.HasFileBytes ? "~" + n : n;
			}
			return "";
		}

		/// <summary>
		/// Installer byte meters beat the zip GET's leftover 100%. Capture lines like
		/// "0.5/1074.1 MB (45%)" live in fileBytes while lastProgress may still be 1 from the zip.
		/// </summary>
		public static float JobProgress01(DownloadManager2Job job){
			if(job == null){ return 0f; }
			if(DownloadManager2InstallSignals.ShowListenWaitUi(job)){
				return WaitPulse01(Time.realtimeSinceStartup);
			}
			if(job.phase == "extracting"){ return 1f; }
			if(DownloadManager2InstallSignals.HasIncompleteFileBytes(job)){
				return job.FileBytesFraction();
			}
			if(job.pipUnpacking){
				float packed = job.HasFileBytes ? job.FileBytesFraction() : 0.92f;
				return Mathf.Min(0.97f, packed);
			}
			float lockP = DownloadManager2InstallSignals.PipLockProgress01(job);
			if(lockP >= 0f){ return lockP; }
			if(job.HasFileBytes){ return job.FileBytesFraction(); }
			float loose = InstallerLooseProgress01(job);
			if(loose >= 0f){ return loose; }
			// Zip GET's leftover 1.0 must not fill the bar during bat launch/install.
			if(job.phase == DownloadManager2InstallSignals.PhaseLaunching
			   || job.phase == DownloadManager2InstallSignals.PhaseInstalling){
				return 0f;
			}
			if(job.lastProgress < 0f){ return 0f; }
			return Mathf.Clamp01(job.lastProgress);
		}

		/// <summary>
		/// Hunyuan / Trellis 1 git and HF tqdm percent with no byte totals. Not the zip GET's leftover 1.0.
		/// </summary>
		static float InstallerLooseProgress01(DownloadManager2Job job){
			if(job == null || job.HasFileBytes || !job.sawInstallerMeter){ return -1f; }
			if(job.phase != DownloadManager2InstallSignals.PhaseLaunching
			   && job.phase != DownloadManager2InstallSignals.PhaseInstalling
			   && !DownloadManager2InstallSignals.IsWaitingForListen(job.phase)){
				return -1f;
			}
			if(job.lastProgress < 0f){ return -1f; }
			return Mathf.Min(0.999f, Mathf.Clamp01(job.lastProgress));
		}

		/// <summary>Zip GET, installer bytes, or percent-only meters (git / HF tqdm) that should show on the card.</summary>
		static bool JobShowsInstallerProgress(DownloadManager2Job job){
			if(job == null || DownloadManager2InstallSignals.ShowListenWaitUi(job)){ return false; }
			if(job.HasFileBytes){ return true; }
			if(job.pipUnpacking){ return true; }
			if(job.pipLockLine > 0){ return true; }
			if(job.phase == "downloading" && job.lastProgress >= 0f){ return true; }
			return InstallerLooseProgress01(job) >= 0f;
		}

		/// <summary>Slow sweep so the wait-for-server bar is visibly moving, not a frozen 100%.</summary>
		public static float WaitPulse01(float realtime){
			return 0.22f + 0.56f * (0.5f + 0.5f * Mathf.Sin(realtime * 2.1f));
		}

		/// <summary>Keep oldest-in-window and newest only. PumpLiveMeters runs every frame.</summary>
		public static void TrimSlopeSamples(List<Vector2> samples, float now, float windowSeconds){
			if(samples == null){ return; }
			while(samples.Count > 1 && now - samples[0].x > windowSeconds){ samples.RemoveAt(0); }
			if(samples.Count > 2){
				Vector2 first = samples[0];
				Vector2 last = samples[samples.Count - 1];
				samples.Clear();
				samples.Add(first);
				samples.Add(last);
			}
		}

		static void ApplyLive(JobLiveBind b, DownloadManager2Job job){
			if(b.phase != null){ b.phase.text = DownloadManager2InstallSignals.UserFacingStatus(job); }
			if(b.pct != null){ b.pct.text = LivePctLabel(job) + (b.etaText ?? ""); }
			if(b.unpackFiles != null){
				// Live unzip proof: counter + newest file names. Only while extracting; hidden otherwise.
				string list = job != null && job.phase == "extracting" && job.unpackFeed != null
					? job.unpackFeed.Snapshot()
					: "";
				bool show = !string.IsNullOrEmpty(list);
				if(b.unpackFiles.gameObject.activeSelf != show){ b.unpackFiles.gameObject.SetActive(show); }
				if(show && b.unpackFiles.text != list){ b.unpackFiles.text = list; }
			}
			if(b.fill != null){
				float p = JobProgress01(job);
				b.fill.localScale = new Vector3(Mathf.Max(0.001f, p), 1f, 1f);
			}
		}

		void Build(){
			var existingCard = transform.Find("DockCard");
			if(existingCard != null){
				if(_canvas == null){ _canvas = gameObject.GetComponent<Canvas>(); }
				_card = existingCard as RectTransform;
				if(_jobsHost == null){ ResolveJobsHost(); }
				EnsureDragHandle();
				EnsureViewportScrollSilo();
				return;
			}
			_canvas = gameObject.GetComponent<Canvas>();
			if(_canvas == null){ _canvas = gameObject.AddComponent<Canvas>(); }
			_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
			_canvas.overrideSorting = true;
			_canvas.sortingOrder = CanvasSortUnderAddonModal;
			if(gameObject.GetComponent<CanvasScaler>() == null){
				var scaler = gameObject.AddComponent<CanvasScaler>();
				scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
				scaler.referenceResolution = new Vector2(1920, 1080);
				scaler.matchWidthOrHeight = 0.5f;
			}
			if(gameObject.GetComponent<GraphicRaycaster>() == null){
				gameObject.AddComponent<GraphicRaycaster>();
			}

			float pad = ProjectUiScale.Space(2);
			var cardGo = new GameObject("DockCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			cardGo.layer = 5;
			cardGo.transform.SetParent(transform, false);
			_card = cardGo.GetComponent<RectTransform>();
			_card.anchorMin = new Vector2(0.5f, 0.5f);
			_card.anchorMax = new Vector2(0.5f, 0.5f);
			_card.pivot = new Vector2(0.5f, 0.5f);
			_card.anchoredPosition = Vector2.zero;
			Vector2 size = ProjectUiScale.ClampModalSize(
				new Rect(0, 0, 1920, 1080), 420f, 640f, 280f, 220f, ProjectUiScale.Space(3));
			_card.sizeDelta = size;
			var cardImg = cardGo.GetComponent<Image>();
			cardImg.color = AuthoredPanel;
			cardImg.raycastTarget = true;

			var vlg = cardGo.AddComponent<VerticalLayoutGroup>();
			vlg.padding = new RectOffset((int)pad, (int)pad, (int)pad, (int)pad);
			vlg.spacing = ProjectUiScale.Space(1);
			vlg.childForceExpandHeight = false;
			vlg.childForceExpandWidth = true;
			vlg.childControlHeight = true;
			vlg.childControlWidth = true;

			EnsureDragHandle();

			_emptyTmp = MakeTmp(cardGo.transform, "Empty", "", 14f, AuthoredBody, false);
			_emptyTmp.gameObject.AddComponent<LayoutElement>().minHeight = ProjectUiScale.Space(6);

			var jobsGo = new GameObject("Jobs", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
			jobsGo.transform.SetParent(cardGo.transform, false);
			var jobsLe = jobsGo.AddComponent<LayoutElement>();
			jobsLe.flexibleHeight = 1f;
			jobsLe.minHeight = ProjectUiScale.Space(12);
			var jobsImg = jobsGo.GetComponent<Image>();
			jobsImg.color = new Color(0f, 0f, 0f, 0.02f);
			jobsImg.raycastTarget = true;
			var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
			vpGo.layer = 5;
			vpGo.transform.SetParent(jobsGo.transform, false);
			var vpRt = vpGo.GetComponent<RectTransform>();
			vpRt.anchorMin = Vector2.zero;
			vpRt.anchorMax = Vector2.one;
			vpRt.offsetMin = Vector2.zero;
			vpRt.offsetMax = new Vector2(-(JobsBarWidth + 2f), 0f);
			var vpImg = vpGo.GetComponent<Image>();
			vpImg.color = new Color(0f, 0f, 0f, 0.02f);
			vpImg.raycastTarget = true;
			vpGo.GetComponent<Mask>().showMaskGraphic = false;
			var content = new GameObject("JobsContent", typeof(RectTransform));
			content.transform.SetParent(vpGo.transform, false);
			_jobsHost = content.transform;
			var crt = content.GetComponent<RectTransform>();
			crt.anchorMin = new Vector2(0f, 1f);
			crt.anchorMax = new Vector2(1f, 1f);
			crt.pivot = new Vector2(0.5f, 1f);
			crt.anchoredPosition = Vector2.zero;
			crt.sizeDelta = new Vector2(0f, 0f);
			var jobsVlg = content.AddComponent<VerticalLayoutGroup>();
			jobsVlg.spacing = ProjectUiScale.Space(1);
			jobsVlg.childForceExpandHeight = false;
			jobsVlg.childForceExpandWidth = true;
			jobsVlg.childControlHeight = true;
			jobsVlg.childControlWidth = true;
			var fitter = content.AddComponent<ContentSizeFitter>();
			fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
			fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
			var scroll = jobsGo.GetComponent<ScrollRect>();
			scroll.content = crt;
			scroll.viewport = vpRt;
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			EnsureViewportScrollSilo();
		}

		void ResolveJobsHost(){
			if(_card == null){ return; }
			var jc = _card.Find("Jobs/Viewport/JobsContent") ?? _card.Find("Jobs/JobsContent");
			if(jc != null){ _jobsHost = jc; }
		}

		/// <summary>
		/// Card-only (never a fullscreen catcher). EventSystem.RaycastAll still sees the viewport
		/// under the overlay; without this marker CameraDolly/orbit eat the same wheel as the job list.
		/// Spec R1.8 — hits stay on the card; 3D view scroll is siloed. docs/specs/download-manager-2.
		/// </summary>
		void EnsureViewportScrollSilo(){
			if(_card == null){
				var t = transform.Find("DockCard");
				if(t != null){ _card = t as RectTransform; }
			}
			if(_card == null){ return; }
			if(_card.GetComponent<MainViewport_RaycastBlocker>() == null){
				_card.gameObject.AddComponent<MainViewport_RaycastBlocker>();
			}
			var cardImg = _card.GetComponent<Image>();
			if(cardImg != null){ cardImg.raycastTarget = true; }
			var jobs = _card.Find("Jobs");
			if(jobs == null){ return; }
			var jobsImg = jobs.GetComponent<Image>();
			if(jobsImg != null){ jobsImg.raycastTarget = true; }
			EnsureJobsScrollChrome();
		}

		void EnsureJobsScrollChrome(){
			if(_card == null){ return; }
			var jobs = _card.Find("Jobs");
			if(jobs == null){ return; }
			var scroll = jobs.GetComponent<ScrollRect>();
			if(scroll == null){ return; }
			Transform viewportT = jobs.Find("Viewport");
			if(viewportT == null){
				var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask));
				vpGo.layer = jobs.gameObject.layer;
				vpGo.transform.SetParent(jobs, false);
				var vpRt = vpGo.GetComponent<RectTransform>();
				vpRt.anchorMin = Vector2.zero;
				vpRt.anchorMax = Vector2.one;
				vpRt.offsetMin = Vector2.zero;
				vpRt.offsetMax = new Vector2(-(JobsBarWidth + 2f), 0f);
				var vpImg = vpGo.GetComponent<Image>();
				vpImg.color = new Color(0f, 0f, 0f, 0.02f);
				vpImg.raycastTarget = true;
				vpGo.GetComponent<Mask>().showMaskGraphic = false;
				viewportT = vpGo.transform;
				var existingContent = jobs.Find("JobsContent");
				if(existingContent != null){ existingContent.SetParent(viewportT, false); }
			}
			var jobsMask = jobs.GetComponent<Mask>();
			if(jobsMask != null){
				jobsMask.enabled = false;
				Destroy(jobsMask);
			}
			ResolveJobsHost();
			scroll.viewport = viewportT as RectTransform;
			if(_jobsHost != null){ scroll.content = _jobsHost as RectTransform; }
			scroll.horizontal = false;
			scroll.vertical = true;
			EnsureJobsScrollbar(scroll, jobs);
		}

		void EnsureJobsScrollbar(ScrollRect scroll, Transform jobs){
			if(scroll == null || jobs == null){ return; }
			Scrollbar bar = scroll.verticalScrollbar;
			if(bar == null){
				var existing = jobs.Find(JobsBarName);
				bar = existing != null ? existing.GetComponent<Scrollbar>() : null;
			}
			if(bar == null){ bar = BuildJobsVerticalScrollbar(jobs); }
			if(bar == null || bar.handleRect == null){ return; }
			scroll.verticalScrollbar = bar;
			scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
			scroll.verticalScrollbarSpacing = 0f;
		}

		Scrollbar BuildJobsVerticalScrollbar(Transform parent){
			var barObj = new GameObject(JobsBarName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			barObj.layer = parent.gameObject.layer;
			barObj.transform.SetParent(parent, false);
			barObj.transform.SetAsLastSibling();
			var barRect = barObj.GetComponent<RectTransform>();
			barRect.anchorMin = new Vector2(1f, 0f);
			barRect.anchorMax = new Vector2(1f, 1f);
			barRect.pivot = new Vector2(1f, 1f);
			barRect.sizeDelta = new Vector2(JobsBarWidth, 0f);
			barRect.anchoredPosition = Vector2.zero;
			var trackImg = barObj.GetComponent<Image>();
			trackImg.sprite = UiRuntimeSprites.SolidRect;
			trackImg.type = Image.Type.Simple;
			trackImg.color = new Color(AuthoredPanel.r * 0.55f, AuthoredPanel.g * 0.55f, AuthoredPanel.b * 0.55f, 0.9f);
			trackImg.raycastTarget = true;
			var areaObj = new GameObject("Sliding Area", typeof(RectTransform));
			areaObj.layer = barObj.layer;
			areaObj.transform.SetParent(barObj.transform, false);
			var areaRect = areaObj.GetComponent<RectTransform>();
			areaRect.anchorMin = Vector2.zero;
			areaRect.anchorMax = Vector2.one;
			areaRect.offsetMin = Vector2.zero;
			areaRect.offsetMax = Vector2.zero;
			var handleObj = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			handleObj.layer = barObj.layer;
			handleObj.transform.SetParent(areaObj.transform, false);
			var handleRect = handleObj.GetComponent<RectTransform>();
			handleRect.anchorMin = Vector2.zero;
			handleRect.anchorMax = Vector2.one;
			handleRect.offsetMin = Vector2.zero;
			handleRect.offsetMax = Vector2.zero;
			var handleImg = handleObj.GetComponent<Image>();
			handleImg.sprite = UiRuntimeSprites.SolidRect;
			handleImg.type = Image.Type.Simple;
			handleImg.color = AuthoredPill;
			handleImg.raycastTarget = true;
			var bar = barObj.AddComponent<Scrollbar>();
			bar.direction = Scrollbar.Direction.BottomToTop;
			bar.handleRect = handleRect;
			bar.targetGraphic = handleImg;
			bar.navigation = new Navigation{ mode = Navigation.Mode.None };
			return bar;
		}

		void EnsureCardStack(){
			if(_card == null){ return; }
			var vlg = _card.GetComponent<VerticalLayoutGroup>();
			bool added = vlg == null;
			if(added){ vlg = _card.gameObject.AddComponent<VerticalLayoutGroup>(); }
			vlg.childForceExpandHeight = false;
			vlg.childForceExpandWidth = true;
			vlg.childControlHeight = true;
			vlg.childControlWidth = true;
			if(added){
				int pad = (int)ProjectUiScale.Space(2);
				vlg.padding = new RectOffset(pad, pad, pad, pad);
				vlg.spacing = ProjectUiScale.Space(1);
			}
			var jobs = _card.Find("Jobs");
			if(jobs != null){
				var jle = jobs.GetComponent<LayoutElement>();
				if(jle == null){ jle = jobs.gameObject.AddComponent<LayoutElement>(); }
				jle.flexibleHeight = 1f;
				if(jle.minHeight < 1f){ jle.minHeight = ProjectUiScale.Space(12); }
			}
		}

		static void ReleaseStretchForLayout(RectTransform rt){
			if(rt == null){ return; }
			rt.anchorMin = new Vector2(0f, 0.5f);
			rt.anchorMax = new Vector2(0f, 0.5f);
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.offsetMin = Vector2.zero;
			rt.offsetMax = Vector2.zero;
		}

		void PinTitleBarLayout(Transform handle){
			if(handle == null){ return; }
			var le = handle.GetComponent<LayoutElement>();
			if(le == null){ le = handle.gameObject.AddComponent<LayoutElement>(); }
			le.minHeight = TitleBarHeight;
			le.preferredHeight = TitleBarHeight;
			le.flexibleHeight = 0f;
			le.flexibleWidth = 1f;
			le.ignoreLayout = false;
		}

		void EnsureDragHandle(){
			if(_card == null){ return; }
			EnsureCardStack();
			var existing = _card.Find("DragHandle");
			if(existing != null){
				PinTitleBarLayout(existing);
				var titleT = existing.Find("Title");
				var tmp = titleT != null ? titleT.GetComponent<TextMeshProUGUI>() : null;
				if(tmp != null){
					tmp.text = "Download Manager 2.0  ·  drag here";
					tmp.fontSize = TitleFontPt;
					tmp.enableAutoSizing = false;
					tmp.enableWordWrapping = false;
					tmp.overflowMode = TextOverflowModes.Ellipsis;
					tmp.raycastTarget = false;
					tmp.alignment = TextAlignmentOptions.MidlineLeft;
				}
			}
			if(existing == null){
				var oldTitle = _card.Find("Title");
				var handleGo = new GameObject("DragHandle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
				handleGo.layer = 5;
				handleGo.transform.SetParent(_card, false);
				handleGo.transform.SetSiblingIndex(0);
				PinTitleBarLayout(handleGo.transform);
				var handleImg = handleGo.GetComponent<Image>();
				handleImg.color = new Color(AuthoredTitle.r, AuthoredTitle.g, AuthoredTitle.b, 0.22f);
				handleImg.raycastTarget = true;
				var header = MakeTmp(handleGo.transform, "Title", "Download Manager 2.0  ·  drag here", TitleFontPt, AuthoredTitle, true);
				header.raycastTarget = false;
				header.enableWordWrapping = false;
				header.enableAutoSizing = false;
				header.overflowMode = TextOverflowModes.Ellipsis;
				header.alignment = TextAlignmentOptions.MidlineLeft;
				if(oldTitle != null){
					oldTitle.gameObject.SetActive(false);
					Destroy(oldTitle.gameObject);
				}
				existing = handleGo.transform;
			}
			var stray = existing.GetComponent<DownloadManager2DockDrag>();
			if(stray != null){
				stray.enabled = false;
				Destroy(stray);
			}
			var drag = _card.GetComponent<DownloadManager2DockDrag>();
			if(drag == null){ drag = _card.gameObject.AddComponent<DownloadManager2DockDrag>(); }
			drag.Init(_card, CanvasRect());
			EnsureTitleClose();
		}

		void EnsureTitleClose(){
			if(_card == null){ return; }
			var handle = _card.Find("DragHandle");
			if(handle == null){ return; }
			PinTitleBarLayout(handle);
			var hlg = handle.GetComponent<HorizontalLayoutGroup>();
			if(hlg == null){ hlg = handle.gameObject.AddComponent<HorizontalLayoutGroup>(); }
			hlg.padding = new RectOffset(8, 6, 2, 2);
			hlg.spacing = 6;
			hlg.childAlignment = TextAnchor.MiddleLeft;
			hlg.childForceExpandHeight = false;
			hlg.childForceExpandWidth = false;
			hlg.childControlWidth = true;
			hlg.childControlHeight = true;
			var title = handle.Find("Title");
			if(title != null){
				ReleaseStretchForLayout(title as RectTransform);
				var tle = title.GetComponent<LayoutElement>();
				if(tle == null){ tle = title.gameObject.AddComponent<LayoutElement>(); }
				tle.flexibleWidth = 1f;
				tle.minWidth = 40f;
				tle.preferredWidth = 0f;
				tle.minHeight = 0f;
				tle.preferredHeight = TitleFontPt + 4f;
				tle.flexibleHeight = 0f;
				var tmp = title.GetComponent<TextMeshProUGUI>();
				if(tmp != null){
					tmp.fontSize = TitleFontPt;
					tmp.enableAutoSizing = false;
					tmp.enableWordWrapping = false;
					tmp.overflowMode = TextOverflowModes.Ellipsis;
					tmp.raycastTarget = false;
					tmp.alignment = TextAlignmentOptions.MidlineLeft;
				}
			}
			var closeT = handle.Find("CloseX");
			Button closeBtn = closeT != null ? closeT.GetComponent<Button>() : null;
			if(closeBtn == null){
				if(closeT != null){ Destroy(closeT.gameObject); }
				closeBtn = MakePill(handle, "CloseX", "X", Hide);
			}
			if(closeBtn != null){
				closeBtn.onClick.RemoveListener(Hide);
				closeBtn.onClick.AddListener(Hide);
				closeBtn.interactable = true;
				closeBtn.transform.SetAsLastSibling();
				ReleaseStretchForLayout(closeBtn.transform as RectTransform);
				var le = closeBtn.GetComponent<LayoutElement>();
				if(le == null){ le = closeBtn.gameObject.AddComponent<LayoutElement>(); }
				le.minWidth = CloseBtnSize;
				le.preferredWidth = CloseBtnSize;
				le.minHeight = CloseBtnSize;
				le.preferredHeight = CloseBtnSize;
				le.flexibleWidth = 0f;
				le.flexibleHeight = 0f;
				le.ignoreLayout = false;
				var closeImg = closeBtn.GetComponent<Image>();
				if(closeImg != null){
					closeImg.raycastTarget = true;
					closeBtn.targetGraphic = closeImg;
				}
				ApplyCatalogCloseChrome(closeBtn);
				AttachTooltip(closeBtn.gameObject,
					"Close this panel. Downloads and generators that are already running keep going.");
			}
			LayoutRebuilder.ForceRebuildLayoutImmediate(handle as RectTransform);
			var oldClose = _card.Find("Close");
			if(oldClose != null){ oldClose.gameObject.SetActive(false); }
		}

		RectTransform CanvasRect(){
			if(_canvas != null){
				var rt = _canvas.transform as RectTransform;
				if(rt != null){ return rt; }
			}
			var self = transform as RectTransform;
			if(self != null){ return self; }
			return gameObject.GetComponent<RectTransform>();
		}

		GameObject SpawnJobCard(DownloadManager2Job job){
			var go = new GameObject("Job_" + job.extract_path, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			go.transform.SetParent(_jobsHost, false);
			go.GetComponent<Image>().color = new Color(AuthoredPanel.r * 0.85f, AuthoredPanel.g * 0.85f, AuthoredPanel.b * 0.85f, 1f);
			go.GetComponent<Image>().raycastTarget = true;
			var v = go.AddComponent<VerticalLayoutGroup>();
			v.padding = new RectOffset(8, 8, 8, 8);
			v.spacing = 4;
			v.childForceExpandHeight = false;
			v.childForceExpandWidth = true;
			v.childControlWidth = true;
			v.childControlHeight = true;
			var cardLe = go.AddComponent<LayoutElement>();
			cardLe.minHeight = ProjectUiScale.Space(10);
			cardLe.preferredHeight = -1f;
			cardLe.flexibleHeight = 0f;

			string title = string.IsNullOrEmpty(job.title)
				? System.IO.Path.GetFileName(job.extract_path.TrimEnd('/'))
				: job.title;
			var headerGo = new GameObject("Header", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
			headerGo.transform.SetParent(go.transform, false);
			headerGo.GetComponent<LayoutElement>().preferredHeight = ProjectUiScale.Space(5);
			headerGo.GetComponent<LayoutElement>().flexibleWidth = 1f;
			var hlg = headerGo.GetComponent<HorizontalLayoutGroup>();
			hlg.spacing = 6;
			hlg.childAlignment = TextAnchor.MiddleLeft;
			hlg.childForceExpandWidth = false;
			hlg.childForceExpandHeight = true;
			hlg.childControlWidth = true;
			hlg.childControlHeight = true;
			var titleTmp = MakeTmp(headerGo.transform, "JobTitle", title, 15f, AuthoredTitle, true);
			titleTmp.enableWordWrapping = false;
			titleTmp.overflowMode = TextOverflowModes.Ellipsis;
			var titleLe = titleTmp.gameObject.AddComponent<LayoutElement>();
			titleLe.flexibleWidth = 1f;
			titleLe.minWidth = 40f;
			titleLe.preferredWidth = 0f;
			bool expanded = false;
			if(!_actionsExpanded.TryGetValue(job.extract_path, out expanded)){
				expanded = false;
				_actionsExpanded[job.extract_path] = false;
			}

			if(job.nonCommercial){
				MakeTmp(go.transform, "NC", "non-commercial", 12f, AuthoredBody, false);
			}
			var phaseTmp = MakeTmp(go.transform, "Phase", DownloadManager2InstallSignals.UserFacingStatus(job), 13f, AuthoredBody, false);
			PinStatusTmp(phaseTmp);
			var pctTmp = MakeTmp(go.transform, "Pct", LivePctLabel(job), 13f, AuthoredBody, false);
			pctTmp.enableWordWrapping = false;
			var fillRt = SpawnMeter(go.transform, job);
			var unpackTmp = MakeTmp(go.transform, "UnpackFiles", "", 12f, AuthoredBody, false);
			PinUnpackFilesTmp(unpackTmp);
			unpackTmp.gameObject.SetActive(false);
			_live.Add(new JobLiveBind{
				extract_path = job.extract_path,
				phase = phaseTmp,
				pct = pctTmp,
				unpackFiles = unpackTmp,
				fill = fillRt,
			});

			var actionsGo = new GameObject("Actions", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
			actionsGo.transform.SetParent(go.transform, false);
			var av = actionsGo.GetComponent<VerticalLayoutGroup>();
			av.spacing = 4;
			av.childForceExpandHeight = false;
			av.childForceExpandWidth = true;
			av.childControlWidth = true;
			av.childControlHeight = true;
			var actionsLe = actionsGo.GetComponent<LayoutElement>();
			actionsLe.flexibleWidth = 1f;
			actionsLe.minHeight = 0f;
			actionsLe.preferredHeight = -1f;

			string keyPath = job.extract_path;
			bool uninstalled = job.phase == DownloadManager2InstallSignals.PhaseUninstalled;
			bool uninstalling = job.uninstalling
				|| job.phase == DownloadManager2InstallSignals.PhaseUninstalling;
			MakePill(actionsGo.transform, "Inspect", "inspect folder", () => {
				DownloadManager2.EnsureExists().OpenExtractInExplorer(keyPath);
			}, uninstalled
				? "This generator was removed. Opens the folder if anything is still on disk."
				: "Open this generator's files on your computer.");
			var uninstallBtn = MakePill(actionsGo.transform, "Uninstall", uninstalling ? "Uninstalling…" : "Uninstall", () => {
				DownloadManager2.EnsureExists().RequestUninstall(keyPath);
			}, uninstalling
				? "Removal is in progress. Please wait until it finishes."
				: (uninstalled
					? "This generator is already removed. Download it again from the catalogue if you need it."
					: "Remove this generator from your computer. You can download it again later from the catalogue."));
			uninstallBtn.interactable = !uninstalling && !uninstalled;
			bool cancelGet = DownloadManager2.JobHasCancelableGet(job);
			bool running = job.cmdPid != 0 || job.ownedPids.Count > 0 || job.launchDetached;
			if(cancelGet || running){
				string stopCaption = cancelGet && !running ? "Cancel download" : "Stop";
				string stopTip = uninstalling
					? "Stop the uninstall program. The generator folder is still deleted afterward."
					: (cancelGet && !running
						? "Stop this download. You can start it again from the catalogue."
						: (job.launchDetached && job.cmdPid == 0 && job.ownedPids.Count == 0
							? "Stop waiting for this start. The generator may keep running until you close it yourself."
							: (!cancelGet
								? "Stop this generator's installer or 3D server."
								: "Stop the download and anything this generator is running.")));
				MakePill(actionsGo.transform, "StopOrCancel", stopCaption, () => {
					DownloadManager2.EnsureExists().StopOrCancel(keyPath);
				}, stopTip);
			}
			Button showCmd = null;
			showCmd = MakePill(actionsGo.transform, "ShowCmd", ShowCmdCaption(job.showCommandWindow), () => {
				job.showCommandWindow = !job.showCommandWindow;
				if(job.ownedPids.Count > 0){
					DownloadManager2Launch.SetTrackedWindowsVisible(job.ownedPids, job.showCommandWindow);
				} else if(job.cmdPid != 0){
					DownloadManager2Launch.SetOwnedTreeWindowsVisible(job.cmdPid, job.showCommandWindow);
				}
				RefreshShowCmdPill(showCmd, job);
			}, ShowCmdTip(job.showCommandWindow));

			var hub = DownloadManager2.EnsureExists();
			bool launchBusy = DownloadManager2.JobBlocksNewLaunch(job);
			void addOpts(System.Collections.Generic.List<DownloadManager2BatOption> opts){
				foreach(var opt in opts){
					var captured = opt;
					string batName = string.IsNullOrEmpty(opt.howToName) ? "Bat" : opt.howToName;
					var btn = MakePill(actionsGo.transform, batName, opt.label, () => {
						DownloadManager2.EnsureExists().LaunchBat(keyPath, captured);
					}, launchBusy && captured.Enabled
						? "This generator is already running. Press Stop before starting another option."
						: BatOptionTip(captured));
					btn.interactable = captured.Enabled && !launchBusy;
				}
			}
			if(job.extracted && !uninstalling){
				string abs = hub.AbsoluteExtractForJob(job);
				string pack = DownloadManager2Paths.ResolvePackRoot(abs);
				var family = job.family;
				if(family == DownloadManager2PackFamily.Unknown){
					family = DownloadManager2Pack.DetectFamily(pack);
					job.family = family;
				}
				addOpts(DownloadManager2Pack.BuildPrimary(pack, family));
				addOpts(DownloadManager2Pack.BuildGradio(pack, family));
				var tertiary = DownloadManager2Pack.BuildTertiary(pack, family);
				if(tertiary.Count > 0){
					MakeTmp(actionsGo.transform, "Also", "Also in this folder", 12f, AuthoredBody, false);
					addOpts(tertiary);
				}
			}

			Button foldBtn = null;
			foldBtn = MakePill(headerGo.transform, "FoldToggle", FoldCaption(expanded), () => {
				bool next;
				if(!_actionsExpanded.TryGetValue(keyPath, out next)){ next = false; }
				next = !next;
				_actionsExpanded[keyPath] = next;
				ApplyActionsFold(go, actionsGo, foldBtn, next, true);
			}, FoldTip(expanded));
			var foldLe = foldBtn.GetComponent<LayoutElement>();
			foldLe.minWidth = 128f;
			foldLe.preferredWidth = 140f;
			foldLe.flexibleWidth = 0f;
			var foldLabel = foldBtn.GetComponentInChildren<TextMeshProUGUI>(true);
			if(foldLabel != null){ foldLabel.gameObject.name = "FoldLabel"; }
			ApplyActionsFold(go, actionsGo, foldBtn, expanded, false);

			return go;
		}

		static string ShowCmdCaption(bool on) =>
			on ? "Show command window: on" : "Show command window: off";

		static string ShowCmdTip(bool on) => on
			? "A command window can show. Click to hide it. The generator keeps running in the background."
			: "The generator runs in the background with no command window. Click only if you need to see the window.";

		static void RefreshShowCmdPill(Button btn, DownloadManager2Job job){
			if(btn == null || job == null){ return; }
			var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
			if(tmp != null){ tmp.text = ShowCmdCaption(job.showCommandWindow); }
			AttachTooltip(btn.gameObject, ShowCmdTip(job.showCommandWindow));
		}

		static string FoldCaption(bool expanded) => expanded ? "Hide actions" : "Show actions";

		static string FoldTip(bool expanded) => expanded
			? "Hide the extra buttons for this generator."
			: "Show extra buttons: open folder, uninstall, stop, and start options.";

		static string BatOptionTip(DownloadManager2BatOption opt){
			if(opt == null){ return "Start this generator."; }
			if(!opt.Enabled){
				return "This start option isn't available in the generator folder.";
			}
			string kind = opt.isSpz
				? "Connects StableProjectorz to this generator."
				: (opt.isGradio
					? "Opens this generator in your web browser."
					: "Runs a setup or start step from this generator's folder.");
			string rec = opt.recommended ? " Suggested option." : "";
			return "Start " + opt.label + ". " + kind + rec;
		}

		void ApplyActionsFold(GameObject jobRoot, GameObject actions, Button foldBtn, bool expanded, bool rebuildNow){
			if(actions != null){ actions.SetActive(expanded); }
			var label = foldBtn != null ? foldBtn.GetComponentInChildren<TextMeshProUGUI>(true) : null;
			if(label != null){ label.text = FoldCaption(expanded); }
			if(foldBtn != null){ AttachTooltip(foldBtn.gameObject, FoldTip(expanded)); }
			if(!rebuildNow){ return; }
			var jobRt = jobRoot != null ? jobRoot.transform as RectTransform : null;
			if(jobRt != null){ LayoutRebuilder.ForceRebuildLayoutImmediate(jobRt); }
			var hostRt = _jobsHost as RectTransform;
			if(hostRt != null){ LayoutRebuilder.ForceRebuildLayoutImmediate(hostRt); }
		}

		static RectTransform SpawnMeter(Transform parent, DownloadManager2Job job){
			var track = new GameObject("MeterTrack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
			track.transform.SetParent(parent, false);
			track.GetComponent<LayoutElement>().preferredHeight = 10f;
			track.GetComponent<LayoutElement>().flexibleWidth = 1f;
			var trackImg = track.GetComponent<Image>();
			trackImg.color = new Color(0f, 0f, 0f, 0.35f);
			trackImg.raycastTarget = false;
			var fillGo = new GameObject("MeterFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
			fillGo.transform.SetParent(track.transform, false);
			var fillImg = fillGo.GetComponent<Image>();
			fillImg.color = AuthoredPill;
			fillImg.raycastTarget = false;
			var frt = fillGo.GetComponent<RectTransform>();
			frt.pivot = new Vector2(0f, 0.5f);
			frt.anchorMin = Vector2.zero;
			frt.anchorMax = Vector2.one;
			frt.offsetMin = Vector2.zero;
			frt.offsetMax = Vector2.zero;
			ApplyLive(new JobLiveBind{ fill = frt }, job);
			return frt;
		}

		TextMeshProUGUI MakeTmp(Transform parent, string name, string text, float pt, Color c, bool bold){
			var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
			go.transform.SetParent(parent, false);
			var tmp = go.AddComponent<TextMeshProUGUI>();
			if(TMP_Settings.defaultFontAsset != null){ tmp.font = TMP_Settings.defaultFontAsset; }
			tmp.text = text;
			tmp.fontSize = pt;
			tmp.color = c;
			tmp.raycastTarget = false;
			tmp.enableWordWrapping = true;
			tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
			return tmp;
		}

		static void PinUnpackFilesTmp(TextMeshProUGUI tmp){
			if(tmp == null){ return; }
			tmp.enableWordWrapping = false;
			tmp.overflowMode = TextOverflowModes.Ellipsis;
			tmp.enableAutoSizing = false;
			tmp.raycastTarget = false;
			var le = tmp.GetComponent<LayoutElement>();
			if(le == null){ le = tmp.gameObject.AddComponent<LayoutElement>(); }
			le.flexibleWidth = 1f;
			// Header + MaxRecent names at 12pt; fixed so the card does not jump as the list scrolls.
			le.minHeight = UnpackListHeight;
			le.preferredHeight = UnpackListHeight;
		}

		static void PinStatusTmp(TextMeshProUGUI tmp){
			if(tmp == null){ return; }
			tmp.enableWordWrapping = true;
			tmp.overflowMode = TextOverflowModes.Ellipsis;
			tmp.maxVisibleLines = 2;
			tmp.enableAutoSizing = false;
			var le = tmp.GetComponent<LayoutElement>();
			if(le == null){ le = tmp.gameObject.AddComponent<LayoutElement>(); }
			le.flexibleWidth = 1f;
			le.minHeight = 18f;
			le.preferredHeight = 36f;
		}

		static void AttachTooltip(GameObject go, string tip){
			if(go == null || string.IsNullOrWhiteSpace(tip)){ return; }
			var tipUi = go.GetComponent<CanShowTooltip_UI>() ?? go.AddComponent<CanShowTooltip_UI>();
			tipUi.set_overrideMessage(tip.Trim());
		}

		Button MakePill(Transform parent, string name, string caption, UnityEngine.Events.UnityAction onClick, string tooltip = null){
			var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
			go.transform.SetParent(parent, false);
			go.GetComponent<LayoutElement>().preferredHeight = ProjectUiScale.Space(4);
			var img = go.GetComponent<Image>();
			img.raycastTarget = true;
			var btn = go.GetComponent<Button>();
			btn.targetGraphic = img;
			btn.interactable = true;
			if(onClick != null){ btn.onClick.AddListener(onClick); }
			btn.navigation = new Navigation{ mode = Navigation.Mode.None };
			var label = MakeTmp(go.transform, "Label", caption, 13f, CatalogButtonText, false);
			label.alignment = TextAlignmentOptions.Center;
			label.raycastTarget = false;
			ApplyCatalogLabelFont(label);
			var lrt = label.rectTransform;
			lrt.anchorMin = Vector2.zero;
			lrt.anchorMax = Vector2.one;
			lrt.offsetMin = Vector2.zero;
			lrt.offsetMax = Vector2.zero;
			ApplyCatalogMenuFace(btn);
			if(!string.IsNullOrEmpty(tooltip)){ AttachTooltip(go, tooltip); }
			return btn;
		}

		static void RememberCatalogChrome(Image sliced, Image cross, TextMeshProUGUI fontSrc){
			if(sliced != null && sliced.sprite != null){
				s_catalogSlice = sliced.sprite;
			}
			if(cross != null && cross.sprite != null){
				s_catalogCross = cross.sprite;
			}
			if(fontSrc != null && fontSrc.font != null){
				s_catalogFont = fontSrc.font;
				s_catalogFontMat = fontSrc.fontSharedMaterial;
			}
		}

		static bool IsPreferredCatalogFace(Image img){
			if(img == null || img.sprite == null || img.type != Image.Type.Sliced){ return false; }
			if(img.GetComponent<Button>() == null){ return false; }
			string n = img.gameObject.name;
			if(n.IndexOf("surface", System.StringComparison.OrdinalIgnoreCase) >= 0){ return false; }
			if(n.IndexOf("open folder", System.StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(n.IndexOf("download button", System.StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(n.IndexOf("close (", System.StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		static void HarvestInspectFont(Transform root){
			if(root == null || s_catalogFont != null){ return; }
			foreach(var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp == null || tmp.font == null){ continue; }
				if(tmp.text != null && tmp.text.IndexOf("inspect folder", System.StringComparison.OrdinalIgnoreCase) >= 0){
					RememberCatalogChrome(null, null, tmp);
					return;
				}
			}
		}

		static void HarvestFromImages(Image[] images, Transform fontRoot){
			if(images == null){ return; }
			Image fallbackSlice = null;
			for(int i = 0; i < images.Length; i++){
				var img = images[i];
				if(img == null){ continue; }
				if(img.name == CloseCrossName && img.sprite != null){
					RememberCatalogChrome(null, img, null);
				}
				if(IsPreferredCatalogFace(img)){
					RememberCatalogChrome(img, null, img.GetComponentInChildren<TextMeshProUGUI>(true));
				} else if(fallbackSlice == null
					&& img.sprite != null
					&& img.type == Image.Type.Sliced
					&& img.GetComponent<Button>() != null){
					fallbackSlice = img;
				}
			}
			if(s_catalogSlice == null && fallbackSlice != null){
				RememberCatalogChrome(fallbackSlice, null, fallbackSlice.GetComponentInChildren<TextMeshProUGUI>(true));
			}
			HarvestInspectFont(fontRoot);
		}

		static void HarvestCatalogChrome(){
			if(s_catalogSlice != null && s_catalogCross != null && s_catalogFont != null){ return; }
			var cat = Gen3D_Catalogue_UI.instance;
			if(cat == null){
				cat = UnityEngine.Object.FindFirstObjectByType<Gen3D_Catalogue_UI>(FindObjectsInactive.Include);
			}
			if(cat != null){
				HarvestFromImages(cat.GetComponentsInChildren<Image>(true), cat.transform);
			}
			if(s_catalogSlice != null && s_catalogCross != null && s_catalogFont != null){ return; }
			var row = UnityEngine.Object.FindFirstObjectByType<Gen3D_CatalogueRow_UI>(FindObjectsInactive.Include);
			if(row != null){
				HarvestFromImages(row.GetComponentsInChildren<Image>(true), row.transform);
			}
		}

		static void ApplyCatalogSlicedFace(Image img, float ppu, Color tint){
			if(img == null){ return; }
			HarvestCatalogChrome();
			if(s_catalogSlice != null){
				img.sprite = s_catalogSlice;
				img.type = Image.Type.Sliced;
				img.pixelsPerUnitMultiplier = ppu;
				img.color = tint;
			} else {
				img.sprite = UiRuntimeSprites.RoundedRectSliced;
				img.type = Image.Type.Sliced;
				img.color = tint;
			}
		}

		static void ApplyCatalogLabelFont(TextMeshProUGUI tmp){
			if(tmp == null){ return; }
			HarvestCatalogChrome();
			if(s_catalogFont != null){
				tmp.font = s_catalogFont;
				if(s_catalogFontMat != null){ tmp.fontSharedMaterial = s_catalogFontMat; }
			}
		}

		void ApplyCatalogMenuFace(Button btn){
			if(btn == null){ return; }
			ApplyCatalogSlicedFace(btn.GetComponent<Image>(), 1.5f, Color.white);
			foreach(var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp == null){ continue; }
				if(tmp.name != "Label" && tmp.name != "FoldLabel"){ continue; }
				tmp.color = CatalogButtonText;
				tmp.enableAutoSizing = false;
				ApplyCatalogLabelFont(tmp);
			}
		}

		void ApplyCatalogCloseChrome(Button btn){
			if(btn == null){ return; }
			ApplyCatalogSlicedFace(btn.GetComponent<Image>(), 2f, CatalogCloseFace);
			foreach(var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp != null){ tmp.gameObject.SetActive(false); }
			}
			Transform crossT = btn.transform.Find(CloseCrossName);
			if(crossT == null){
				var go = new GameObject(CloseCrossName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
				go.layer = btn.gameObject.layer;
				go.transform.SetParent(btn.transform, false);
				var crt = go.GetComponent<RectTransform>();
				crt.anchorMin = new Vector2(0.18f, 0.19f);
				crt.anchorMax = new Vector2(0.83f, 0.83f);
				crt.offsetMin = Vector2.zero;
				crt.offsetMax = Vector2.zero;
				crossT = go.transform;
			}
			var glyph = crossT.GetComponent<Image>();
			if(glyph == null){ glyph = crossT.gameObject.AddComponent<Image>(); }
			HarvestCatalogChrome();
			if(s_catalogCross != null){
				glyph.sprite = s_catalogCross;
				glyph.type = Image.Type.Simple;
			} else {
				glyph.sprite = UiRuntimeSprites.GetLineIcon(StudioLineIcon.Close);
				glyph.type = Image.Type.Simple;
			}
			glyph.preserveAspect = true;
			glyph.color = CatalogCloseGlyph;
			glyph.raycastTarget = false;
		}

		void ApplyCatalogFacesUnder(Transform root){
			if(root == null){ return; }
			HarvestCatalogChrome();
			foreach(var btn in root.GetComponentsInChildren<Button>(true)){
				if(btn == null){ continue; }
				if(btn.name == "CloseX"){
					ApplyCatalogCloseChrome(btn);
					continue;
				}
				ApplyCatalogMenuFace(btn);
			}
		}

		void ApplyThemeTokens(){
			if(_card == null){ return; }
			if(!SpzUiThemeOps.ShouldRecolorBoundChrome){
				SpzUiThemeOps.RestoreBoundChromeUnder(_card);
				ApplyCatalogFacesUnder(_card);
				PinStatusTmpsUnder(_card);
				return;
			}
			ApplyCatalogFacesUnder(_card);
			var t = SpzUiThemeOps.Active;
			if(t == null){ return; }
			var img = _card.GetComponent<Image>();
			if(img != null){ SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.panelBg); }
			SpzUiThemeOps.ApplyBoundChromeRolesUnder(_card, new SpzUiThemeRoleMatrixOptions());
			foreach(var tmp in _card.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp.name == "FoldLabel" || tmp.name == "Title"){
					SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, tmp.fontSize);
				} else if(tmp.name == "Label" || tmp.name == "JobTitle"){
					SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, tmp.fontSize);
				} else {
					SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, tmp.fontSize);
				}
			}
			foreach(var btn in _card.GetComponentsInChildren<Button>(true)){
				SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
			}
			foreach(var child in _card.GetComponentsInChildren<Image>(true)){
				if(child == null){ continue; }
				if(child.name == "MeterFill"){
					SpzUiThemeOps.ApplyBoundChromeGraphic(child, t.accent);
				} else if(child.name == "MeterTrack"){
					var wash = t.panelBg;
					wash.a = 0.35f;
					SpzUiThemeOps.ApplyBoundChromeGraphic(child, wash);
				} else if(child.name == JobsBarName){
					SpzUiThemeOps.ApplyBoundChromeGraphic(child, t.fieldBg);
				} else if(child.name == "Handle"){
					SpzUiThemeOps.ApplyBoundChromeGraphic(child, t.accent);
				} else if(child.name == CloseCrossName){
					SpzUiThemeOps.ApplyBoundChromeIconTint(child, t.iconTint);
				}
			}
			var handle = _card.Find("DragHandle");
			if(handle != null){
				var himg = handle.GetComponent<Image>();
				if(himg != null){
					var wash = t.accent;
					wash.a = 0.22f;
					SpzUiThemeOps.ApplyBoundChromeGraphic(himg, wash);
				}
				var titleTmp = handle.Find("Title") != null
					? handle.Find("Title").GetComponent<TextMeshProUGUI>()
					: null;
				if(titleTmp != null){
					titleTmp.enableWordWrapping = false;
					titleTmp.enableAutoSizing = false;
					titleTmp.overflowMode = TextOverflowModes.Ellipsis;
					titleTmp.fontSize = TitleFontPt;
				}
			}
			PinStatusTmpsUnder(_card);
		}

		static void PinStatusTmpsUnder(Transform root){
			if(root == null){ return; }
			foreach(var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp != null && tmp.name == "Phase"){ PinStatusTmp(tmp); }
			}
		}
	}

	/// <summary>
	/// Drag the title bar or card chrome (not buttons / job scroll). Overlay camera is always null. Spec C5 / R1.8.
	/// </summary>
	public sealed class DownloadManager2DockDrag : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, ICancelHandler, IScrollHandler, IPointerExitHandler {
		RectTransform _card;
		RectTransform _canvasRt;
		Vector2 _pointerStart;
		Vector2 _cardStart;
		bool _dragging;
		readonly Vector3[] _corners = new Vector3[4];

		public void Init(RectTransform card, RectTransform canvasRt){
			_card = card;
			_canvasRt = canvasRt;
			if(_canvasRt == null && card != null){
				_canvasRt = card.root as RectTransform;
			}
		}

		public void OnInitializePotentialDrag(PointerEventData eventData){
			if(HitsInteractiveChild(eventData)){ return; }
			eventData.useDragThreshold = false;
		}

		public void OnBeginDrag(PointerEventData eventData){
			_dragging = false;
			if(_card == null || _canvasRt == null){ return; }
			if(HitsInteractiveChild(eventData)){ return; }
			if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(
				_canvasRt, eventData.position, OverlayCam(), out _pointerStart)){
				return;
			}
			_cardStart = _card.anchoredPosition;
			_dragging = true;
		}

		public void OnDrag(PointerEventData eventData){
			if(!_dragging || _card == null || _canvasRt == null){ return; }
			if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(
				_canvasRt, eventData.position, OverlayCam(), out var now)){
				return;
			}
			_card.anchoredPosition = _cardStart + (now - _pointerStart);
			ClampToCanvas();
		}

		public void OnEndDrag(PointerEventData eventData){
			StopDrag();
		}

		public void OnCancel(BaseEventData eventData){
			StopDrag();
		}

		public void OnScroll(PointerEventData eventData){
			if(_card == null || eventData == null){ return; }
			if(!RectTransformUtility.RectangleContainsScreenPoint(_card, eventData.position, OverlayCam())){
				return;
			}
			GameObject hit = eventData.pointerCurrentRaycast.gameObject;
			if(hit != null){
				var fromHit = hit.GetComponentInParent<ScrollRect>();
				if(fromHit != null && fromHit.transform != _card && fromHit.transform.IsChildOf(_card)){
					return;
				}
			}
			var scroll = _card.GetComponentInChildren<ScrollRect>(true);
			if(scroll != null){ scroll.OnScroll(eventData); }
		}

		public void OnPointerExit(PointerEventData eventData){
			if(_card == null){ return; }
			GameObject next = eventData != null ? eventData.pointerCurrentRaycast.gameObject : null;
			if(next != null && (next.transform == _card || next.transform.IsChildOf(_card))){
				return;
			}
			var es = EventSystem.current;
			if(es == null){ return; }
			var sel = es.currentSelectedGameObject;
			if(sel != null && sel.transform.IsChildOf(_card)){
				es.SetSelectedGameObject(null);
			}
		}

		void StopDrag(){
			if(_dragging){ ClampToCanvas(); }
			_dragging = false;
		}

		static Camera OverlayCam() => null;

		bool HitsInteractiveChild(PointerEventData eventData){
			if(_card == null || eventData == null){ return false; }
			GameObject hit = eventData.pointerCurrentRaycast.gameObject;
			if(hit == null){ hit = eventData.pointerPressRaycast.gameObject; }
			if(hit == null){ hit = eventData.pointerPress; }
			if(hit == null){ return false; }
			var btn = hit.GetComponentInParent<Button>();
			if(btn != null && btn.transform != _card && btn.transform.IsChildOf(_card)){ return true; }
			var bar = hit.GetComponentInParent<Scrollbar>();
			if(bar != null && bar.transform.IsChildOf(_card)){ return true; }
			var scroll = hit.GetComponentInParent<ScrollRect>();
			if(scroll != null && scroll.transform.IsChildOf(_card)){ return true; }
			return false;
		}

		void ClampToCanvas(){
			if(_card == null || _canvasRt == null){ return; }
			Rect canvasRect = _canvasRt.rect;
			_card.GetWorldCorners(_corners);
			float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
			for(int i = 0; i < 4; i++){
				Vector3 lp = _canvasRt.InverseTransformPoint(_corners[i]);
				minX = Mathf.Min(minX, lp.x);
				maxX = Mathf.Max(maxX, lp.x);
				minY = Mathf.Min(minY, lp.y);
				maxY = Mathf.Max(maxY, lp.y);
			}
			float dx = 0f;
			float dy = 0f;
			float cardW = maxX - minX;
			float cardH = maxY - minY;
			if(cardW <= canvasRect.width){
				if(minX < canvasRect.xMin){ dx = canvasRect.xMin - minX; }
				else if(maxX > canvasRect.xMax){ dx = canvasRect.xMax - maxX; }
			}
			if(cardH <= canvasRect.height){
				if(minY < canvasRect.yMin){ dy = canvasRect.yMin - minY; }
				else if(maxY > canvasRect.yMax){ dy = canvasRect.yMax - maxY; }
			}
			if(dx != 0f || dy != 0f){
				_card.anchoredPosition += new Vector2(dx, dy);
			}
		}
	}
}
