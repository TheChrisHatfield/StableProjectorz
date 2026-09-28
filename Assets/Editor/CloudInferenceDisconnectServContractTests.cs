using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Reflection;

/// <summary>
/// Cloud Disconnect must clear SERV immediately via mark_sd_disconnected wiring.
/// </summary>
public sealed class CloudInferenceDisconnectServContractTests {

	[Test]
	public void ForceMarkDisconnected_ClearsCloudEmblemAndConnected() {
		var go = new GameObject("CloudDisconnectServTest");
		try {
			var ui = go.AddComponent<spz.ConnectionPanel_UI>();
			var dimGo = new GameObject("dim");
			dimGo.transform.SetParent(go.transform);
			var dim = dimGo.AddComponent<TextMeshProUGUI>();
			dim.text = "2D";
			typeof(spz.ConnectionPanel_UI).GetField(
				"_dim_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, dim);
			SetPanelKind(ui, 0);
			ui.ApplySdInferenceEmblem(connected: true, cloudInference: true);
			Assert.That(ui.isCloudInferenceConnected, Is.True);
			ui.ForceMarkDisconnected();
			Assert.That(ui.isConnected, Is.False);
			Assert.That(ui.isCloudInferenceConnected, Is.False);
			Assert.That(dim.text, Is.EqualTo("2D"));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void DisconnectCloud_SourceCallsMarkSdDisconnected() {
		string initPath = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CloudInferenceSPZ", "__init__.py");
		string sockPath = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(File.Exists(initPath), Is.True);
		Assert.That(File.Exists(sockPath), Is.True);
		string init = File.ReadAllText(initPath);
		string sock = File.ReadAllText(sockPath);
		Assert.That(init, Does.Contain("mark_sd_disconnected"));
		Assert.That(init, Does.Contain("disconnect_cloud"));
		Assert.That(init, Does.Contain("add_foldout(\"More\", start_open=True)"));
		Assert.That(init, Does.Contain("collapse_foldout(fold_id)"));
		Assert.That(sock, Does.Contain("spz.cmd.mark_sd_disconnected"));
		Assert.That(sock, Does.Contain("MarkSdDisconnected"));
		Assert.That(sock, Does.Contain("spz.cmd.get_sd_connection"));
		Assert.That(sock, Does.Contain("spz.cmd.set_sd_connection"));
		Assert.That(init, Does.Contain("resolve_listen_port"));
		Assert.That(init, Does.Contain("_restore_serv_endpoint"));
		Assert.That(init, Does.Contain("set_connection_endpoint"));
	}

	[Test]
	public void SetConnectionEndpoint_UpdatesIpAndPort() {
		var go = new GameObject("ServRerouteTest");
		try {
			var ui = go.AddComponent<spz.ConnectionPanel_UI>();
			var panelGo = new GameObject("panel");
			panelGo.transform.SetParent(go.transform);
			var panelRt = panelGo.AddComponent<RectTransform>();
			var ipGo = new GameObject("ip");
			ipGo.transform.SetParent(go.transform);
			var ip = ipGo.AddComponent<TMPro.TMP_InputField>();
			ip.text = "127.0.0.1";
			var portGo = new GameObject("port");
			portGo.transform.SetParent(go.transform);
			var portField = portGo.AddComponent<spz.IntegerInputField>();
			var portTmp = portGo.AddComponent<TMPro.TMP_InputField>();
			portField.SetInputField(portTmp);
			portField.SetValueWithoutNotify("7860");
			typeof(spz.ConnectionPanel_UI).GetField(
				"_panel", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, panelRt);
			typeof(spz.ConnectionPanel_UI).GetField(
				"_ip_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, ip);
			typeof(spz.ConnectionPanel_UI).GetField(
				"_port_text", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, portField);
			typeof(spz.ConnectionPanel_UI).GetField(
				"_did_init", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ui, true);
			SetPanelKind(ui, 0);
			Assert.That(ui.SetConnectionEndpoint("127.0.0.1", 17860), Is.True);
			Assert.That(ui.ip_text, Is.EqualTo("127.0.0.1"));
			Assert.That(ui.port, Is.EqualTo(17860));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	static void SetPanelKind(spz.ConnectionPanel_UI ui, int kind) {
		var kindType = typeof(spz.ConnectionPanel_UI).GetNestedType(
			"ConnectionPanel_Kind", BindingFlags.NonPublic);
		Assert.That(kindType, Is.Not.Null);
		typeof(spz.ConnectionPanel_UI).GetField(
			"_panelKind", BindingFlags.Instance | BindingFlags.NonPublic)
			.SetValue(ui, System.Enum.ToObject(kindType, kind));
	}
}
