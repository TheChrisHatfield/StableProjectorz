using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;

/// <summary>
/// SD SERV chip stays authored "2D" plus the signal bars. Cloud vs local is
/// <c>isCloudInferenceConnected</c>, not a wider caption.
/// </summary>
public sealed class ConnectionPanelCloudEmblemContractTests {

	[Test]
	public void PingJsonMarksCloudInference_ShimTrue() {
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference(
			"{\"status\":\"ok\",\"cloud_inference\":true}"), Is.True);
	}

	[Test]
	public void PingJsonMarksCloudInference_LocalForgeFalse() {
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference("{\"status\":\"ok\"}"), Is.False);
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference(
			"{\"status\":\"ok\",\"cloud_inference\":false}"), Is.False);
	}

	[Test]
	public void PingJsonMarksCloudInference_HtmlAndEmptyAreNotCloud() {
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference(null), Is.False);
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference(""), Is.False);
		Assert.That(ConnectionPanel_UI.PingJsonMarksCloudInference("<html>ok</html>"), Is.False);
	}

	[Test]
	public void ApplySdInferenceEmblem_CloudLocalAndDisconnectRestore2D() {
		var root = new GameObject("ConnCloudEmblem", typeof(RectTransform));
		root.SetActive(false);
		try {
			var dimGo = new GameObject("text (2d vs 3d)", typeof(RectTransform));
			dimGo.transform.SetParent(root.transform, false);
			var dim = dimGo.AddComponent<TextMeshProUGUI>();
			dim.text = "2D";

			var ui = root.AddComponent<ConnectionPanel_UI>();
			SetPanelKind(ui, 0);
			typeof(ConnectionPanel_UI).GetField(
				"_dim_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, dim);

			ui.ApplySdInferenceEmblem(connected: true, cloudInference: true);
			Assert.That(dim.text, Is.EqualTo("2D"));
			Assert.That(ui.isCloudInferenceConnected, Is.True);

			ui.ApplySdInferenceEmblem(connected: true, cloudInference: false);
			Assert.That(dim.text, Is.EqualTo("2D"));
			Assert.That(ui.isCloudInferenceConnected, Is.False);

			ui.ApplySdInferenceEmblem(connected: false, cloudInference: false);
			Assert.That(dim.text, Is.EqualTo("2D"));
		}
		finally {
			UnityEngine.Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void ConnectedChip_KeepsAuthored2DBesideSignalBars() {
		var root = new GameObject("ConnChipFit", typeof(RectTransform));
		root.SetActive(false);
		try {
			var btnGo = new GameObject("connection (button)", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
			btnGo.transform.SetParent(root.transform, false);
			var btnRt = btnGo.GetComponent<RectTransform>();
			btnRt.sizeDelta = new Vector2(50.9278f, 25.46f);

			var iconGo = new GameObject("icon", typeof(RectTransform), typeof(UnityEngine.UI.Image));
			iconGo.transform.SetParent(btnGo.transform, false);
			iconGo.GetComponent<UnityEngine.UI.Image>().enabled = true;

			var dimGo = new GameObject("text (2d vs 3d)", typeof(RectTransform));
			dimGo.transform.SetParent(btnGo.transform, false);
			var dimRt = dimGo.GetComponent<RectTransform>();
			dimRt.anchoredPosition = new Vector2(5.1f, 0f);
			dimRt.sizeDelta = new Vector2(20.6297f, 20f);
			var dim = dimGo.AddComponent<TextMeshProUGUI>();
			dim.text = "2D";
			dim.fontSize = 15f;
			dim.overflowMode = TextOverflowModes.Ellipsis;

			var ui = root.AddComponent<ConnectionPanel_UI>();
			SetPanelKind(ui, 0);
			typeof(ConnectionPanel_UI).GetField("_dim_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, dim);
			typeof(ConnectionPanel_UI).GetField("_openPanel_button", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, btnGo.GetComponent<UnityEngine.UI.Button>());
			typeof(ConnectionPanel_UI).GetField("_connectionIcon", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, iconGo.GetComponent<UnityEngine.UI.Image>());

			ui.ApplySdInferenceEmblem(connected: true, cloudInference: false);
			Assert.That(dim.text, Is.EqualTo("2D"));
			Assert.That(dim.overflowMode, Is.EqualTo(TextOverflowModes.Overflow));
			Assert.That(btnRt.sizeDelta.x, Is.EqualTo(50.9278f).Within(0.05f),
				"connected chip stays the authored width so the signal bars stay beside 2D");
			Assert.That(dimRt.sizeDelta.x, Is.EqualTo(20.6297f).Within(0.05f));

			ui.ApplySdInferenceEmblem(connected: false, cloudInference: false);
			Assert.That(dim.text, Is.EqualTo("2D"));
			Assert.That(btnRt.sizeDelta.x, Is.EqualTo(50.9278f).Within(0.05f));
			Assert.That(dimRt.sizeDelta.x, Is.EqualTo(20.6297f).Within(0.05f));
		}
		finally {
			UnityEngine.Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void ApplySdInferenceEmblem_TrellisLeavesAuthoredDimText() {
		var root = new GameObject("ConnTrellisEmblem", typeof(RectTransform));
		root.SetActive(false);
		try {
			var dimGo = new GameObject("text (2d vs 3d)", typeof(RectTransform));
			dimGo.transform.SetParent(root.transform, false);
			var dim = dimGo.AddComponent<TextMeshProUGUI>();
			dim.text = "3D";

			var ui = root.AddComponent<ConnectionPanel_UI>();
			SetPanelKind(ui, 1);
			typeof(ConnectionPanel_UI).GetField(
				"_dim_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, dim);

			ui.ApplySdInferenceEmblem(connected: true, cloudInference: true);
			Assert.That(dim.text, Is.EqualTo("3D"));
			Assert.That(ui.isCloudInferenceConnected, Is.False);
		}
		finally {
			UnityEngine.Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void CheckConnection_SourceWiresPingJsonToEmblem() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs");
		Assert.That(File.Exists(path), Is.True);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("PingJsonMarksCloudInference"));
		Assert.That(src, Does.Contain("ApplySdInferenceEmblem"));
		Assert.That(src, Does.Contain("downloadHandler.text"));
		Assert.That(src, Does.Contain("isCloudInferenceConnected"));
		Assert.That(src, Does.Contain("request.timeout = 2"),
			"Cloud Inference ping must use a short timeout so Disconnect does not stick SERV green.");
	}

	[Test]
	public void NomadServCaption_DoesNotEllipsisClipLocalCloud() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs");
		string src = File.ReadAllText(path);
		int apply = src.IndexOf("void ApplyThemeTokens()", StringComparison.Ordinal);
		Assert.That(apply, Is.GreaterThan(0));
		int next = src.IndexOf("void OnOpenPanel_Button", apply, StringComparison.Ordinal);
		if (next < 0) next = src.Length;
		string body = src.Substring(apply, next - apply);
		Assert.That(body, Does.Not.Contain("TextOverflowModes.Ellipsis"),
			"Ellipsis must not clip the 2D caption into the signal bars");
		Assert.That(body, Does.Contain("TextOverflowModes.Overflow"));
		Assert.That(body, Does.Not.Contain("HideAuthoredGraphicForTheme(_connectionIcon)"),
			"theme restore must not hide the signal bars after the authored chip has painted");
		Assert.That(body, Does.Contain("ApplyBoundChromeReadableBodyTmp(_dim_text, status, 9f)"));
	}

	static void SetPanelKind(ConnectionPanel_UI ui, int kind) {
		var kindType = typeof(ConnectionPanel_UI).GetNestedType(
			"ConnectionPanel_Kind", BindingFlags.NonPublic);
		Assert.That(kindType, Is.Not.Null);
		typeof(ConnectionPanel_UI).GetField(
			"_panelKind", BindingFlags.Instance | BindingFlags.NonPublic)
			.SetValue(ui, Enum.ToObject(kindType, kind));
	}
}
