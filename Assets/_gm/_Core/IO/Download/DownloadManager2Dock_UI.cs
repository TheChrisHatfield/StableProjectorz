using System.Collections.Generic;
using TMPro;
using UnityEngine;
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
		static readonly Color AuthoredPillText = new Color(0.18f, 0.12f, 0.16f, 1f);

		Canvas _canvas;
		RectTransform _card;
		Transform _jobsHost;
		TextMeshProUGUI _emptyTmp;
		readonly List<GameObject> _spawned = new List<GameObject>();

		public Canvas OverlayCanvas => _canvas;

		public static DownloadManager2Dock_UI Ensure(){
			var existing = FindFirstObjectByType<DownloadManager2Dock_UI>(FindObjectsInactive.Include);
			if(existing != null){ return existing; }

			var go = new GameObject("DownloadManager2_DockCanvas");
			go.hideFlags = HideFlags.DontSave;
			go.layer = 5;
			var dock = go.AddComponent<DownloadManager2Dock_UI>();
			dock.Build();
			return dock;
		}

		void Awake(){
			SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
		}

		void OnEnable(){
			ApplyThemeTokens();
		}

		void OnDestroy(){
			SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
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
			if(_canvas == null){ Build(); }
			gameObject.SetActive(true);
			if(_canvas != null){ _canvas.enabled = !AddonManager_UI.IsModalOpen; }
			RebuildJobCards();
			ApplyThemeTokens();
		}

		public void Hide(){
			if(_canvas != null){ _canvas.enabled = false; }
			gameObject.SetActive(false);
		}

		public void RebuildJobCards(){
			if(_jobsHost == null){ return; }
			for(int i = 0; i < _spawned.Count; i++){
				if(_spawned[i] != null){ Destroy(_spawned[i]); }
			}
			_spawned.Clear();

			var hub = DownloadManager2.instance;
			if(hub == null || hub.DialogueCount == 0){
				if(_emptyTmp != null){
					_emptyTmp.gameObject.SetActive(true);
					_emptyTmp.text = "No generator jobs. Open the 3D catalogue, or check the network.";
				}
				return;
			}
			if(_emptyTmp != null){ _emptyTmp.gameObject.SetActive(false); }

			foreach(var job in hub.Jobs.AllJobs){
				_spawned.Add(SpawnJobCard(job));
			}
			ApplyThemeTokens();
		}

		void Build(){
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
			_card.anchorMin = new Vector2(1f, 1f);
			_card.anchorMax = new Vector2(1f, 1f);
			_card.pivot = new Vector2(1f, 1f);
			_card.anchoredPosition = new Vector2(-pad, -pad);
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

			var header = MakeTmp(cardGo.transform, "Title", "Download Manager 2.0", 18f, AuthoredTitle, true);
			var headerLe = header.gameObject.AddComponent<LayoutElement>();
			headerLe.preferredHeight = ProjectUiScale.Space(3);

			var close = MakePill(cardGo.transform, "Close", "Close dock", () => {
				DownloadManager2.EnsureExists().CloseDock();
			});
			close.GetComponent<LayoutElement>().preferredHeight = ProjectUiScale.Space(4);

			_emptyTmp = MakeTmp(cardGo.transform, "Empty", "", 14f, AuthoredBody, false);
			_emptyTmp.gameObject.AddComponent<LayoutElement>().minHeight = ProjectUiScale.Space(6);

			var jobsGo = new GameObject("Jobs", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Mask), typeof(ScrollRect));
			jobsGo.transform.SetParent(cardGo.transform, false);
			var jobsLe = jobsGo.AddComponent<LayoutElement>();
			jobsLe.flexibleHeight = 1f;
			jobsLe.minHeight = ProjectUiScale.Space(12);
			var jobsImg = jobsGo.GetComponent<Image>();
			jobsImg.color = new Color(0f, 0f, 0f, 0.02f);
			jobsImg.raycastTarget = true;
			jobsGo.GetComponent<Mask>().showMaskGraphic = false;
			var content = new GameObject("JobsContent", typeof(RectTransform));
			content.transform.SetParent(jobsGo.transform, false);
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
			scroll.viewport = jobsGo.GetComponent<RectTransform>();
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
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
			v.childControlWidth = true;
			var cardLe = go.AddComponent<LayoutElement>();
			cardLe.minHeight = ProjectUiScale.Space(20);
			cardLe.preferredHeight = -1f;
			cardLe.flexibleHeight = 0f;

			string title = string.IsNullOrEmpty(job.title)
				? System.IO.Path.GetFileName(job.extract_path.TrimEnd('/'))
				: job.title;
			MakeTmp(go.transform, "JobTitle", title, 15f, AuthoredTitle, true);
			if(job.nonCommercial){
				MakeTmp(go.transform, "NC", "non-commercial", 12f, AuthoredBody, false);
			}
			MakeTmp(go.transform, "Phase", job.phase ?? "idle", 13f, AuthoredBody, false);
			float pct = job.lastProgress;
			string pctTxt = pct < 0f ? "failed" : (pct <= 0f && job.cmdPid != 0 ? "working…" : (Mathf.Clamp01(pct) * 100f).ToString("0") + "%");
			MakeTmp(go.transform, "Pct", pctTxt, 13f, AuthoredBody, false);
			string logTail = job.log.Count == 0 ? "" : string.Join("\n", job.log.GetRange(Mathf.Max(0, job.log.Count - 8), Mathf.Min(8, job.log.Count)));
			MakeTmp(go.transform, "Log", logTail, 11f, AuthoredBody, false);
			MakeTmp(go.transform, "Path", job.extract_path, 11f, AuthoredBody, false);

			MakePill(go.transform, "Inspect", "inspect folder", () => {
				DownloadManager2.EnsureExists().OpenExtractInExplorer(job.extract_path);
			});
			MakePill(go.transform, "Cancel", "Cancel download", () => {
				DownloadManager2.EnsureExists().CancelDownload(job.extract_path);
			});
			MakePill(go.transform, "Stop", "Stop", () => {
				DownloadManager2.EnsureExists().StopLaunch(job.extract_path);
			});
			MakePill(go.transform, "ShowCmd", job.showCommandWindow ? "Show command window: on" : "Show command window: off", () => {
				job.showCommandWindow = !job.showCommandWindow;
				DownloadManager2.EnsureExists().OpenDock();
			});

			var hub = DownloadManager2.EnsureExists();
			void addOpts(System.Collections.Generic.List<DownloadManager2BatOption> opts){
				foreach(var opt in opts){
					var captured = opt;
					var key = job.extract_path;
					var btn = MakePill(go.transform, opt.howToName, opt.label, () => {
						DownloadManager2.EnsureExists().LaunchBat(key, captured);
					});
					btn.GetComponent<Button>().interactable = opt.Enabled;
				}
			}
			if(job.extracted){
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
					MakeTmp(go.transform, "Also", "Also in this folder", 12f, AuthoredBody, false);
					addOpts(tertiary);
				}
			}

			return go;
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

		Button MakePill(Transform parent, string name, string caption, UnityEngine.Events.UnityAction onClick){
			var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
			go.transform.SetParent(parent, false);
			go.GetComponent<LayoutElement>().preferredHeight = ProjectUiScale.Space(4);
			go.GetComponent<Image>().color = AuthoredPill;
			go.GetComponent<Image>().raycastTarget = true;
			var btn = go.GetComponent<Button>();
			btn.onClick.AddListener(onClick);
			var label = MakeTmp(go.transform, "Label", caption, 13f, AuthoredPillText, false);
			label.alignment = TextAlignmentOptions.Center;
			label.raycastTarget = false;
			var lrt = label.rectTransform;
			lrt.anchorMin = Vector2.zero;
			lrt.anchorMax = Vector2.one;
			lrt.offsetMin = Vector2.zero;
			lrt.offsetMax = Vector2.zero;
			return btn;
		}

		void ApplyThemeTokens(){
			if(_card == null){ return; }
			if(!SpzUiThemeOps.ShouldRecolorBoundChrome){
				SpzUiThemeOps.RestoreBoundChromeUnder(_card);
				return;
			}
			var t = SpzUiThemeOps.Active;
			if(t == null){ return; }
			var img = _card.GetComponent<Image>();
			if(img != null){ SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.panelBg); }
			SpzUiThemeOps.ApplyBoundChromeRolesUnder(_card, new SpzUiThemeRoleMatrixOptions());
			foreach(var tmp in _card.GetComponentsInChildren<TextMeshProUGUI>(true)){
				if(tmp.name == "Label"){
					SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, tmp.fontSize);
				} else {
					SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, tmp.fontSize);
				}
			}
			foreach(var btn in _card.GetComponentsInChildren<Button>(true)){
				SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
			}
		}
	}
}
