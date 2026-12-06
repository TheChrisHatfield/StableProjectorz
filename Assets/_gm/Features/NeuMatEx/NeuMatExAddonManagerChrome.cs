using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// NeuMatEx_REV T7 / R206 — Add-on Manager tab+panel (not CommandRibbon) + IL2CPP chrome.
//
// Connectivity: tab AND panel must both exist. Do not skip tab because a panel ref is set.
// Sprites: UiRuntimeSprites only (IL2CPP-safe; no Unity builtin resource lookup). Scale: ProjectUiScale.
// Job UI MUST NOT show success if socket down, compile failed, or after cancel (R48).
// MUST NOT gate MainViewport hover on AddonManager_UI.IsModalOpen alone.

namespace spz.NeuMatEx {

public sealed class NeuMatExAddonManagerChromeJob {
	public bool PanelAssigned;
	public bool TabExists;
	public bool SkipBecausePanelAssigned;
	public bool UseBuiltinResourceSprites;
	public bool PlaceOnCommandRibbon;
	public bool GateViewportOnModalOpenAlone;
	public bool SocketListening = true;
	public bool CompileFailed;
	public bool Cancelled;
	public bool ShowSuccessCaption;
	public bool PlayerIl2Cpp;
}

public sealed class NeuMatExAddonManagerChromeResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public bool TabExists;
	public bool PanelExists;
	public bool UsedBuiltinResource;
	public string Caption = string.Empty;
	public string Host = string.Empty;
}

public static class NeuMatExAddonManagerChrome {
	public const string TabId = "NeuMatEx_Tab";
	public const string PanelId = "NeuMatEx_JobPanel";
	public const string HostId = "NeuMatEx_Host";
	public const string TabLabel = "NeuMatEx";
	public const string IdleCaption = "jobs";
	/// <summary>cmp-60: the TTO panel button names this arm explicitly (no silent default).</summary>
	public const string TtoArmButton = "uncertainty_guided";
	public const string HostAddonManager = "AddonManager_UI";

	public static NeuMatExAddonManagerChromeResult Run(NeuMatExAddonManagerChromeJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (job.PlaceOnCommandRibbon)
			return Fail("T7 job UI lives in AddonManager_UI, not CommandRibbon_UI (R206)");
		if (job.GateViewportOnModalOpenAlone)
			return Fail("MUST NOT gate MainViewport hover on IsModalOpen alone (R206)");
		if (job.UseBuiltinResourceSprites)
			return Fail("IL2CPP MUST NOT use Unity builtin resource lookup for add-on chrome (R206)");
		if (job.SkipBecausePanelAssigned && !job.TabExists)
			return Fail("tab+panel connectivity: do not skip tab because panel ref is set (R206)");
		if (!job.PanelAssigned && job.TabExists)
			return Fail("tab without panel is incomplete (R206)");
		if (!job.PanelAssigned && !job.TabExists)
			return Fail("tab and panel MUST both exist (R206)");

		// t9 loop 39: the tab must really exist. A panel assignment alone no longer stands in for the tab.
		bool tab = job.TabExists;
		bool panel = job.PanelAssigned;
		if (!tab || !panel)
			return Fail("tab and panel MUST both exist (R206)");

		if (!job.SocketListening && job.ShowSuccessCaption)
			return Fail("UI MUST NOT show success if the socket is down (R48/R206)");
		if (job.CompileFailed && job.ShowSuccessCaption)
			return Fail("UI MUST NOT show success if compile failed (R20/R48)");
		if (job.Cancelled && job.ShowSuccessCaption)
			return Fail("UI MUST NOT show success=true after cancel (R48/R206)");

		return new NeuMatExAddonManagerChromeResult {
			Ok = true,
			Stage = job.PlayerIl2Cpp ? "player_il2cpp_chrome" : "addon_manager_tab_panel",
			TabExists = true,
			PanelExists = true,
			UsedBuiltinResource = false,
			Caption = IdleCaption,
			Host = HostAddonManager
		};
	}

	public static string CaptionForState(bool socketListening, bool compileFailed, bool cancelled) {
		if (!socketListening) return "socket down";
		if (compileFailed) return "compile failed";
		if (cancelled) return "cancelled";
		return IdleCaption;
	}

	/// <summary>Shared job API for the panel buttons. Never shown as success unless the response says so.</summary>
	public static readonly NeuMatExJobApi Jobs = new NeuMatExJobApi();

	/// <summary>JSON-RPC job_start request for a panel button (R202 names). Extract uses six_live (R206).</summary>
	public static JObject BuildJobStartRequest(string kind, string profile) {
		var p = new JObject {
			["kind"] = kind,
			["profile"] = profile
		};
		if (string.Equals(kind, NeuMatExJobApi.KindExtract, StringComparison.Ordinal))
			p["view_policy"] = NeuMatExLmrmExtract.ViewPolicySixLive;
		// cmp-60: generate and TTO buttons name their table5 layout; TTO also names its arm (R202, no silent default).
		if (string.Equals(kind, NeuMatExJobApi.KindGenerate, StringComparison.Ordinal) ||
		    string.Equals(kind, NeuMatExJobApi.KindTto, StringComparison.Ordinal))
			p["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis;
		if (string.Equals(kind, NeuMatExJobApi.KindTto, StringComparison.Ordinal))
			p["tto_arm"] = TtoArmButton;
		return new JObject {
			["jsonrpc"] = "2.0",
			["id"] = Guid.NewGuid().ToString("N"),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = p
		};
	}

	/// <summary>Status caption for a job_start response. Null or protocol error is "socket down"; any failure is never success (R48).</summary>
	public static string CaptionForResponse(JObject response) {
		if (response == null) return CaptionForState(false, false, false);
		if (response["error"] != null && response["error"].Type != JTokenType.Null)
			return CaptionForState(true, true, false);
		JToken result = response["result"];
		if (result == null || result.Type != JTokenType.Object)
			return CaptionForState(false, false, false);
		bool ok = result["success"] != null && result["success"].Type == JTokenType.Boolean && (bool)result["success"];
		if (!ok) {
			string err = TextOrNull(result["error"]) ?? string.Empty;
			if (err.Length > 60) err = err.Substring(0, 60);
			return string.IsNullOrEmpty(err) ? "failed" : "failed: " + err;
		}
		// cmp-59: RPC accept is not a host start. Bind-only (host_ok false) is never shown as started.
		bool hostOk = result["host_ok"] != null && result["host_ok"].Type == JTokenType.Boolean && (bool)result["host_ok"];
		if (!hostOk) {
			string herr = TextOrNull(result["host_error"]) ?? TextOrNull(result["error"]) ?? string.Empty;
			if (herr.Length > 60) herr = herr.Substring(0, 60);
			return string.IsNullOrEmpty(herr) ? "bind-only" : "bind-only: " + herr;
		}
		// cmp-72: "started" requires an explicit inference_complete true (R48). Host accept without inference is not started.
		bool inferDone = result["inference_complete"] != null && result["inference_complete"].Type == JTokenType.Boolean && (bool)result["inference_complete"];
		return inferDone ? "started" : "accepted: no inference";
	}

	// t9 loop 39: a non-string field reads as absent instead of throwing from the click handler.
	static string TextOrNull(JToken t) => t != null && t.Type == JTokenType.String ? (string)t : null;

	static void OnJobButton(TMP_Text status, string kind, string profile) {
		status.text = "running " + kind + "...";
		JObject response = Jobs.Process(BuildJobStartRequest(kind, profile));
		NeuMatExWorkerSampleStatus.RefreshFromSibling(NeuMatExProjectContext.LastSpzPath);
		NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(NeuMatExProjectContext.LastSpzPath);
		ModelsHandler_3D mh = ModelsHandler_3D.instance;
		if (mh != null) {
			NeuMatExViewportTextureSource.BindBaseColorFromSelection(mh.selectedRenderers);
			NeuMatExViewportTextureProbe.ApplyToSelected(mh.selectedRenderers);
		} else {
			// t9 fix (Q12): no selection instance means no bind; drop any earlier one.
			NeuMatExViewportTextureProbe.ClearBindings();
			NeuMatExViewportTextureProbe.BaseColor = null;
		}
		status.text = StatusText(CaptionForResponse(response));
	}

	/// <summary>cmp-39: bind-lock line. Shown only after a manifest is written; always says it is not success.</summary>
	public static string BindStatusLine() {
		string path = NeuMatExProjectContext.LastBindManifestPath;
		return string.IsNullOrEmpty(path) ? string.Empty : "bind-lock written (not success, no inference): " + path;
	}

	/// <summary>Panel status: head caption, viewport line, then the bind-lock line when one exists.</summary>
	public static string StatusText(string head) {
		string text = head + "\n" + ViewportStatusLine(CurrentViewportPlan());
		string bind = BindStatusLine();
		if (!string.IsNullOrEmpty(bind))
			text += "\n" + bind;
		// cmp-41: worker-sample state: none, refused, or unmatched. Never a match.
		text += "\nworker sample: " + NeuMatExWorkerSampleStatus.Current;
		// cmp-43: tracer-worker state: none, refused, or shape accepted. Never a success or a run.
		text += "\ntracer worker: " + NeuMatExTracerWorkerStatus.Current;
		// cmp-45: checkpoint state: none, refused, or files present (no encode, InferComplete false).
		// Loop 4: show only the state recorded for the current project (a state from another project reads as none).
		return text + "\ncheckpoint: " + NeuMatExCheckpointStatus.CurrentFor(NeuMatExProjectContext.LastSpzPath);
	}

	/// <summary>Text colour token for panel labels (Nomad recolours via BoundChrome only; builtin keeps authored look).</summary>
	public static readonly Color TextToken = new Color(0.89f, 0.89f, 0.91f, 1f);
	/// <summary>cmp-61: job button face and accent for the gated Selectable chrome (Default build keeps these as authored).</summary>
	public static readonly Color ButtonFace = new Color(0.22f, 0.22f, 0.26f, 1f);
	public static readonly Color ButtonAccent = new Color(0.30f, 0.30f, 0.38f, 1f);

	/// <summary>Viewport source for the panel line. Until a worker preview or base-color map exists, this is "none" (no fake texture).</summary>
	public static NeuMatExViewportBindPlan CurrentViewportPlan() {
		return NeuMatExViewportBindPlanner.Resolve(
			NeuMatExViewportTextureProbe.HasWorkerPreview,
			NeuMatExViewportTextureProbe.HasBaseColor);
	}

	public static string ViewportStatusLine(NeuMatExViewportBindPlan plan) {
		if (plan == null || string.Equals(plan.Mode, NeuMatExViewportBindPlan.ModeNone, StringComparison.Ordinal))
			return "viewport: no preview yet";
		return "viewport: " + plan.Caption;
	}

	/// <summary>
	/// Runtime attach under AddonManager panel. Creates missing tab or panel; skips only when both exist.
	/// </summary>
	public static NeuMatExAddonManagerChromeResult EnsureUnder(Transform managerPanel) {
		if (managerPanel == null)
			return Fail("AddonManager panel transform is null (R206)");
		Transform host = managerPanel.Find(HostId);
		if (host == null) {
			var go = new GameObject(HostId);
			go.layer = managerPanel.gameObject.layer;
			go.transform.SetParent(managerPanel, false);
			var rt = go.AddComponent<RectTransform>();
			rt.anchorMin = new Vector2(0f, 1f);
			rt.anchorMax = new Vector2(1f, 1f);
			var vlg = go.AddComponent<VerticalLayoutGroup>();
			vlg.padding = new RectOffset(
				Mathf.RoundToInt(ProjectUiScale.Space(1)),
				Mathf.RoundToInt(ProjectUiScale.Space(1)),
				Mathf.RoundToInt(ProjectUiScale.Space(1)),
				Mathf.RoundToInt(ProjectUiScale.Space(1)));
			vlg.spacing = ProjectUiScale.Space(1);
			vlg.childForceExpandHeight = false;
			vlg.childForceExpandWidth = true;
			var le = go.AddComponent<LayoutElement>();
			le.minHeight = ProjectUiScale.Space(8);
			le.preferredHeight = ProjectUiScale.Space(10);
			Transform filter = managerPanel.Find("FilterBar");
			if (filter != null)
				go.transform.SetSiblingIndex(filter.GetSiblingIndex() + 1);
			host = go.transform;
		}

		Transform tab = host.Find(TabId);
		if (tab == null)
			tab = CreateTab(host).transform;
		Transform panel = host.Find(PanelId);
		if (panel == null)
			panel = CreateJobPanel(host).transform;

		return new NeuMatExAddonManagerChromeResult {
			Ok = true,
			Stage = "addon_manager_tab_panel",
			TabExists = tab != null,
			PanelExists = panel != null,
			UsedBuiltinResource = false,
			Caption = IdleCaption,
			Host = HostAddonManager
		};
	}

	static GameObject CreateTab(Transform host) {
		var go = new GameObject(TabId);
		go.layer = host.gameObject.layer;
		go.transform.SetParent(host, false);
		var img = go.AddComponent<Image>();
		img.sprite = UiRuntimeSprites.SolidRect;
		img.type = Image.Type.Simple;
		img.raycastTarget = true;
		go.AddComponent<Button>();
		var le = go.AddComponent<LayoutElement>();
		le.minHeight = ProjectUiScale.Space(4);
		le.preferredHeight = ProjectUiScale.Space(4);
		var labelGo = new GameObject("Label");
		labelGo.layer = go.layer;
		labelGo.transform.SetParent(go.transform, false);
		var tmp = labelGo.AddComponent<TextMeshProUGUI>();
		tmp.text = TabLabel;
		tmp.fontSize = 14f;
		tmp.alignment = TextAlignmentOptions.Center;
		tmp.raycastTarget = false;
		if (TMP_Settings.defaultFontAsset != null)
			tmp.font = TMP_Settings.defaultFontAsset;
		var lrt = labelGo.GetComponent<RectTransform>();
		lrt.anchorMin = Vector2.zero;
		lrt.anchorMax = Vector2.one;
		lrt.offsetMin = Vector2.zero;
		lrt.offsetMax = Vector2.zero;
		return go;
	}

	static GameObject CreateJobPanel(Transform host) {
		var go = new GameObject(PanelId);
		go.layer = host.gameObject.layer;
		go.transform.SetParent(host, false);
		var img = go.AddComponent<Image>();
		img.sprite = UiRuntimeSprites.SolidRect;
		img.type = Image.Type.Simple;
		img.color = new Color(0.12f, 0.12f, 0.14f, 1f);
		var le = go.AddComponent<LayoutElement>();
		le.minHeight = ProjectUiScale.Space(6);
		le.preferredHeight = ProjectUiScale.Space(6);
		var labelGo = new GameObject("Status");
		labelGo.layer = go.layer;
		labelGo.transform.SetParent(go.transform, false);
		var tmp = labelGo.AddComponent<TextMeshProUGUI>();
		NeuMatExWorkerSampleStatus.RefreshFromSibling(NeuMatExProjectContext.LastSpzPath);
		tmp.text = StatusText(IdleCaption);
		tmp.fontSize = 12f;
		tmp.alignment = TextAlignmentOptions.Left;
		tmp.raycastTarget = false;
		if (TMP_Settings.defaultFontAsset != null)
			tmp.font = TMP_Settings.defaultFontAsset;
		var lrt = labelGo.GetComponent<RectTransform>();
		lrt.anchorMin = Vector2.zero;
		lrt.anchorMax = new Vector2(1f, 0.5f);
		lrt.offsetMin = new Vector2(ProjectUiScale.Space(1), 0f);
		lrt.offsetMax = Vector2.zero;

		// Nomad: the gated helper snapshots the fully built label, then mutates (nomad-theme-silo rule 2).
		// Builtin default restores that built state. Must run after alignment/font are set above.
		SpzUiThemeOps.ApplyBoundChromeTmp(tmp, TextToken, 12f);

		var row = new GameObject("Buttons");
		row.layer = go.layer;
		row.transform.SetParent(go.transform, false);
		var rowRt = row.AddComponent<RectTransform>();
		rowRt.anchorMin = new Vector2(0f, 0.5f);
		rowRt.anchorMax = Vector2.one;
		rowRt.offsetMin = new Vector2(ProjectUiScale.Space(1), 0f);
		rowRt.offsetMax = new Vector2(-ProjectUiScale.Space(1), -ProjectUiScale.Space(1));
		var hlg = row.AddComponent<HorizontalLayoutGroup>();
		hlg.spacing = ProjectUiScale.Space(1);
		hlg.childForceExpandWidth = true;
		hlg.childForceExpandHeight = true;
		AddJobButton(row.transform, "Compile", NeuMatExJobApi.KindCompile, "mvp", tmp);
		AddJobButton(row.transform, "Extract", NeuMatExJobApi.KindExtract, "mvp", tmp);
		AddJobButton(row.transform, "Generate", NeuMatExJobApi.KindGenerate, "path_c", tmp);
		AddJobButton(row.transform, "TTO", NeuMatExJobApi.KindTto, "mvp", tmp);
		return go;
	}

	static void AddJobButton(Transform parent, string label, string kind, string profile, TMP_Text status) {
		var go = new GameObject(label + "Button");
		go.layer = parent.gameObject.layer;
		go.transform.SetParent(parent, false);
		var img = go.AddComponent<Image>();
		img.sprite = UiRuntimeSprites.SolidRect;
		img.type = Image.Type.Simple;
		img.color = new Color(0.22f, 0.22f, 0.26f, 1f);
		img.raycastTarget = true;
		var btn = go.AddComponent<Button>();
		btn.onClick.AddListener(() => OnJobButton(status, kind, profile));
		var le = go.AddComponent<LayoutElement>();
		le.minHeight = ProjectUiScale.Space(4);
		var labelGo = new GameObject("Label");
		labelGo.layer = go.layer;
		labelGo.transform.SetParent(go.transform, false);
		var tmp = labelGo.AddComponent<TextMeshProUGUI>();
		tmp.text = label;
		tmp.fontSize = 12f;
		tmp.alignment = TextAlignmentOptions.Center;
		tmp.raycastTarget = false;
		if (TMP_Settings.defaultFontAsset != null)
			tmp.font = TMP_Settings.defaultFontAsset;
		var lrt = labelGo.GetComponent<RectTransform>();
		lrt.anchorMin = Vector2.zero;
		lrt.anchorMax = Vector2.one;
		lrt.offsetMin = Vector2.zero;
		lrt.offsetMax = Vector2.zero;
		// Nomad: gated label theme (nomad-theme-silo). RestoreBoundChromeUnder on the panel unwinds it.
		SpzUiThemeOps.ApplyBoundChromeTmp(tmp, TextToken, 12f);
		// cmp-61: gated Selectable chrome on the job button. The helper snapshots authored state before any mutation.
		SpzUiThemeOps.ApplyBoundChromeSelectable(btn, ButtonFace, ButtonAccent);
	}

	static NeuMatExAddonManagerChromeResult Fail(string error) {
		return new NeuMatExAddonManagerChromeResult { Ok = false, Error = error, Stage = "error" };
	}

	public static bool SourceUsesBuiltinResource(string chromeCsPath) {
		if (string.IsNullOrEmpty(chromeCsPath) || !File.Exists(chromeCsPath))
			return true;
		string src = File.ReadAllText(chromeCsPath);
		string needle = "Resources." + "GetBuiltinResource";
		int i = src.IndexOf(needle, StringComparison.Ordinal);
		while (i >= 0) {
			int after = i + needle.Length;
			if (after < src.Length && (src[after] == '<' || src[after] == '('))
				return true;
			i = src.IndexOf(needle, after, StringComparison.Ordinal);
		}
		return false;
	}
}

}
