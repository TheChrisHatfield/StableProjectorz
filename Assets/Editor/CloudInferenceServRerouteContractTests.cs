using System.IO;
using NUnit.Framework;

/// <summary>
/// Cloud Inference dual-route: alternate shim port + SERV snapshot/restore wiring.
/// </summary>
public sealed class CloudInferenceServRerouteContractTests {

	[Test]
	public void Connect_AbortsRestoreServOnFailure() {
		string init = ReadInit();
		Assert.That(init, Does.Contain("def _abort_connect"));
		Assert.That(init, Does.Contain("_restore_serv_endpoint"));
		int abort = init.IndexOf("def _abort_connect", System.StringComparison.Ordinal);
		string abortBody = init.Substring(abort, System.Math.Min(400, init.Length - abort));
		Assert.That(abortBody, Does.Contain("stop_shim"));
	}

	[Test]
	public void Shim_StopResetsListenEndpoint() {
		string shim = ReadShim();
		Assert.That(shim, Does.Contain("_LISTEN_PORT = DEFAULT_PORT"));
		int stop = shim.IndexOf("def stop_shim", System.StringComparison.Ordinal);
		string body = shim.Substring(stop, System.Math.Min(500, shim.Length - stop));
		Assert.That(body, Does.Contain("_LISTEN_PORT = DEFAULT_PORT"));
	}

	[Test]
	public void ConnectCloud_InvokeCallback_HasExtendedTimeout() {
		string ui = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		string src = File.ReadAllText(ui);
		Assert.That(src, Does.Contain("CloudInferenceSPZ"));
		Assert.That(src, Does.Contain("connect_cloud"));
		int i = src.IndexOf("SendCallbackToPythonCrtn", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(900, src.Length - i));
		Assert.That(body, Does.Contain("connect_cloud"));
		Assert.That(body, Does.Contain("? 25 : 8"));
	}

	static string ReadInit() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CloudInferenceSPZ", "__init__.py");
		Assert.That(File.Exists(path), Is.True);
		return File.ReadAllText(path);
	}

	static string ReadShim() {
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CloudInferenceSPZ", "forge_shim.py");
		Assert.That(File.Exists(path), Is.True);
		return File.ReadAllText(path);
	}
}
