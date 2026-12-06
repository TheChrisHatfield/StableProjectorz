using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using spz;
using spz.NeuMatEx;

public sealed class NeuMatExAddonManagerChromeContractTests {

	[Test]
	public void Ensure_TabAndPanel_BothExist() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true
		});
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TabExists, Is.True);
		Assert.That(r.PanelExists, Is.True);
		Assert.That(r.Host, Is.EqualTo(NeuMatExAddonManagerChrome.HostAddonManager));
	}

	// t9 loop 39: a panel with no tab must not pass as having a tab. Run used to report TabExists=true here.
	[Test]
	public void Q_Loop39_PanelWithoutTab_Fails() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = false
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("tab"));
	}

	// t9 loop 39: CaptionForResponse runs on every job button click. A non-string error must not throw.
	[Test]
	public void Q_Loop39_NonStringError_CaptionDoesNotThrow() {
		var response = new Newtonsoft.Json.Linq.JObject {
			["result"] = new Newtonsoft.Json.Linq.JObject {
				["success"] = false,
				["error"] = new Newtonsoft.Json.Linq.JObject { ["x"] = 1 }
			}
		};
		string caption = null;
		Assert.DoesNotThrow(() => caption = NeuMatExAddonManagerChrome.CaptionForResponse(response));
		Assert.That(caption, Is.EqualTo("failed"));
	}

	[Test]
	public void Connectivity_SkipTabBecausePanel_Fails() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = false,
			SkipBecausePanelAssigned = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("connectivity"));
	}

	[Test]
	public void CommandRibbon_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			PlaceOnCommandRibbon = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("CommandRibbon"));
	}

	[Test]
	public void BuiltinResource_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			UseBuiltinResourceSprites = true,
			PlayerIl2Cpp = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("builtin resource"));
	}

	[Test]
	public void ViewportGate_ModalOpenAlone_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			GateViewportOnModalOpenAlone = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("IsModalOpen"));
	}

	[Test]
	public void SuccessCaption_SocketDown_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			SocketListening = false,
			ShowSuccessCaption = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("socket"));
	}

	[Test]
	public void SuccessCaption_CompileFailed_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			CompileFailed = true,
			ShowSuccessCaption = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("compile"));
	}

	[Test]
	public void SuccessCaption_AfterCancel_FailsClosed() {
		NeuMatExAddonManagerChromeResult r = NeuMatExAddonManagerChrome.Run(new NeuMatExAddonManagerChromeJob {
			PanelAssigned = true,
			TabExists = true,
			Cancelled = true,
			ShowSuccessCaption = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("cancel"));
	}

	[Test]
	public void Source_NoGetBuiltinResource_And_ManagerHook() {
		string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
		string chrome = Path.Combine(root, "Assets", "_gm", "Features", "NeuMatEx", "NeuMatExAddonManagerChrome.cs");
		string mgr = Path.Combine(root, "Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(File.Exists(chrome), Is.True, chrome);
		Assert.That(NeuMatExAddonManagerChrome.SourceUsesBuiltinResource(chrome), Is.False);
		string mgrSrc = File.ReadAllText(mgr);
		Assert.That(mgrSrc, Does.Contain("NeuMatExAddonManagerChrome.EnsureUnder"));
		string sock = Path.Combine(root, "Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(File.ReadAllText(sock), Does.Contain("CancelInFlightOnQuit"));
	}

	[Test]
	public void EnsureUnder_CreatesTabWhenPanelHostExists() {
		var root = new GameObject("AddonManager_Panel");
		try {
			var filter = new GameObject("FilterBar");
			filter.transform.SetParent(root.transform, false);
			NeuMatExAddonManagerChromeResult first = NeuMatExAddonManagerChrome.EnsureUnder(root.transform);
			Assert.That(first.Ok, Is.True, first.Error);
			Assert.That(root.transform.Find(NeuMatExAddonManagerChrome.HostId + "/" + NeuMatExAddonManagerChrome.TabId), Is.Not.Null);
			Assert.That(root.transform.Find(NeuMatExAddonManagerChrome.HostId + "/" + NeuMatExAddonManagerChrome.PanelId), Is.Not.Null);
			int kids = root.transform.Find(NeuMatExAddonManagerChrome.HostId).childCount;
			NeuMatExAddonManagerChromeResult again = NeuMatExAddonManagerChrome.EnsureUnder(root.transform);
			Assert.That(again.Ok, Is.True, again.Error);
			Assert.That(root.transform.Find(NeuMatExAddonManagerChrome.HostId).childCount, Is.EqualTo(kids), "retry must not duplicate tab+panel");
		} finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void CaptionForState_NeverBareSuccessOnFail() {
		Assert.That(NeuMatExAddonManagerChrome.CaptionForState(false, false, false), Does.Not.Contain("success"));
		Assert.That(NeuMatExAddonManagerChrome.CaptionForState(true, true, false), Does.Contain("compile"));
		Assert.That(NeuMatExAddonManagerChrome.CaptionForState(true, false, true), Does.Contain("cancelled"));
	}

	[Test]
	public void JobButton_SharesSocketServerJobInstance() {
		string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
		string sock = Path.Combine(root, "Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(File.Exists(sock), Is.True, sock);
		string src = File.ReadAllText(sock);
		Assert.That(src, Does.Contain("NeuMatExAddonManagerChrome.Jobs"));
		Assert.That(NeuMatExAddonManagerChrome.Jobs, Is.Not.Null);
	}

	[Test]
	public void JobButton_CompileRequest_UsesJobStartMvp() {
		JObject req = NeuMatExAddonManagerChrome.BuildJobStartRequest(NeuMatExJobApi.KindCompile, "mvp");
		Assert.That((string)req["method"], Is.EqualTo(NeuMatExJobApi.MethodJobStart));
		Assert.That((string)req["params"]["kind"], Is.EqualTo(NeuMatExJobApi.KindCompile));
		Assert.That((string)req["params"]["profile"], Is.EqualTo("mvp"));
		Assert.That(req["params"]["view_policy"], Is.Null);
	}

	[Test]
	public void JobButton_ExtractRequest_UsesSixLiveViewPolicy() {
		JObject req = NeuMatExAddonManagerChrome.BuildJobStartRequest(NeuMatExJobApi.KindExtract, "mvp");
		Assert.That((string)req["params"]["kind"], Is.EqualTo(NeuMatExJobApi.KindExtract));
		Assert.That((string)req["params"]["view_policy"], Is.EqualTo("six_live"));
	}

	[Test]
	public void JobButton_Caption_NullResponse_IsSocketDown() {
		Assert.That(NeuMatExAddonManagerChrome.CaptionForResponse(null), Is.EqualTo("socket down"));
	}

	[Test]
	public void JobButton_Caption_ProtocolError_NeverSuccess() {
		var err = new JObject { ["jsonrpc"] = "2.0", ["error"] = new JObject { ["code"] = -32601 } };
		string cap = NeuMatExAddonManagerChrome.CaptionForResponse(err);
		Assert.That(cap, Does.Not.Contain("started"));
	}

	[Test]
	public void JobButton_Caption_DomainFailure_NeverStarted() {
		var fail = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject { ["success"] = false, ["error"] = "compile failed" }
		};
		string cap = NeuMatExAddonManagerChrome.CaptionForResponse(fail);
		Assert.That(cap, Does.Not.Contain("started"));
		Assert.That(cap, Does.Contain("failed"));
	}

	[Test]
	public void JobButton_Caption_HostOkWithoutInference_IsNotStarted() {
		var ok = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject { ["success"] = true, ["host_ok"] = true, ["error"] = "" }
		};
		Assert.That(NeuMatExAddonManagerChrome.CaptionForResponse(ok), Is.EqualTo("accepted: no inference"));
	}

	[TearDown]
	public void TearDownTheme() {
		SpzUiThemeOps.ResetTheme();
	}

	[Test]
	public void ViewportLine_NoSource_SaysNoPreviewYet() {
		string line = NeuMatExAddonManagerChrome.ViewportStatusLine(NeuMatExAddonManagerChrome.CurrentViewportPlan());
		Assert.That(line, Is.EqualTo("viewport: no preview yet"));
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(line), Is.False);
	}

	[Test]
	public void ViewportLine_WorkerPreview_LabelledNotPathTrace() {
		string line = NeuMatExAddonManagerChrome.ViewportStatusLine(NeuMatExViewportBindPlanner.Resolve(true, true));
		Assert.That(line, Is.EqualTo("viewport: worker preview"));
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(line), Is.False);
	}

	[Test]
	public void ViewportLine_BaseColorOnly_Labelled() {
		string line = NeuMatExAddonManagerChrome.ViewportStatusLine(NeuMatExViewportBindPlanner.Resolve(false, true));
		Assert.That(line, Is.EqualTo("viewport: base color"));
	}

	static TMPro.TextMeshProUGUI StatusLabel(GameObject root) {
		Transform t = root.transform.Find(NeuMatExAddonManagerChrome.HostId + "/" + NeuMatExAddonManagerChrome.PanelId + "/Status");
		return t == null ? null : t.GetComponent<TMPro.TextMeshProUGUI>();
	}

	[Test]
	public void PanelStatus_BuiltinDefault_KeepsAuthoredLook() {
		SpzUiThemeOps.ResetTheme();
		var root = new GameObject("AddonManager_Panel");
		try {
			var filter = new GameObject("FilterBar");
			filter.transform.SetParent(root.transform, false);
			Assert.That(NeuMatExAddonManagerChrome.EnsureUnder(root.transform).Ok, Is.True);
			TMPro.TextMeshProUGUI status = StatusLabel(root);
			Assert.That(status, Is.Not.Null);
			Assert.That(status.text, Does.Contain("viewport: no preview yet"));
			Assert.That(status.fontSize, Is.EqualTo(12f));
		} finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void PanelStatus_Nomad_ThenRestoreUnder_ReturnsToBuiltLook() {
		SpzUiThemeOps.ResetTheme();
		var builtRoot = new GameObject("BuiltRoot");
		Color builtColor;
		try {
			var filter = new GameObject("FilterBar");
			filter.transform.SetParent(builtRoot.transform, false);
			Assert.That(NeuMatExAddonManagerChrome.EnsureUnder(builtRoot.transform).Ok, Is.True);
			builtColor = StatusLabel(builtRoot).color;
		} finally {
			Object.DestroyImmediate(builtRoot);
		}

		Assert.That(SpzUiThemeOps.TryApplyTheme(
			"p1-experiment",
			new Newtonsoft.Json.Linq.JObject {
				["control_bg"] = "#292A2EFF",
				["accent"] = "#F2CA50FF",
				["text_primary"] = "#E3E2E7FF",
			},
			"replace",
			out string error), Is.True, error);

		var nomadRoot = new GameObject("NomadRoot");
		try {
			var filter = new GameObject("FilterBar");
			filter.transform.SetParent(nomadRoot.transform, false);
			Assert.That(NeuMatExAddonManagerChrome.EnsureUnder(nomadRoot.transform).Ok, Is.True);
			TMPro.TextMeshProUGUI status = StatusLabel(nomadRoot);
			Assert.That(status.color, Is.Not.EqualTo(builtColor), "Nomad must theme the status label");

			SpzUiThemeOps.ResetTheme();
			SpzUiThemeOps.RestoreBoundChromeUnder(nomadRoot.transform);
			Assert.That(StatusLabel(nomadRoot).color, Is.EqualTo(builtColor), "leave path must restore built look");
		} finally {
			Object.DestroyImmediate(nomadRoot);
		}
	}
}
