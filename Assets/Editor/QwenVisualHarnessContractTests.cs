using System.IO;
using NUnit.Framework;
using spz.QwenVisual;

/// <summary>
/// T1: local Instruct snapshot bind, fail-closed, no Hub download, JSON-RPC status wired before FastPath.
/// </summary>
public sealed class QwenVisualHarnessContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DefaultPath_MatchesSpecR4() {
		Assert.That(QwenVisualHarness.DefaultLocalSnapshot,
			Is.EqualTo(@"F:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/models/Qwen/Qwen3-VL-30B-A3B-Instruct"));
		Assert.That(QwenVisualHarness.InstructId, Is.EqualTo("Qwen3-VL-30B-A3B-Instruct"));
	}

	[Test]
	public void MissingDirectory_FailsClosed_NoDownload() {
		var bind = QwenVisualHarness.BindLocal(Path.Combine(Path.GetTempPath(), "spz-qwen-missing-" + Path.GetRandomFileName()));
		Assert.That(bind.Ok, Is.False);
		Assert.That(bind.HubDownloadAttempted, Is.False);
		Assert.That(bind.WeightsLoaded, Is.False);
		Assert.That(bind.Error, Does.Contain("fail closed"));
		Assert.That(bind.Error, Does.Contain("no Hub download"));
	}

	[Test]
	public void HarnessSource_HasNoHubDownload() {
		string src = Read("Assets", "_gm", "Features", "QwenVisual", "QwenVisualHarness.cs");
		Assert.That(src, Does.Not.Contain("hf_hub"));
		Assert.That(src, Does.Not.Contain("HuggingFace"));
		Assert.That(src, Does.Not.Contain("DownloadFile"));
		Assert.That(src, Does.Contain("fail closed"));
	}

	[Test]
	public void SocketServer_WiresStatus_BeforeFastPathGate() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		int status = src.IndexOf("spz.cmd.qwen_visual_status", System.StringComparison.Ordinal);
		int fastPathGate = src.IndexOf("FastPath_API not ready", System.StringComparison.Ordinal);
		Assert.That(status, Is.GreaterThan(0));
		Assert.That(fastPathGate, Is.GreaterThan(status));
		Assert.That(src, Does.Contain("\"spz.cmd.qwen_visual_status\""));
	}

	[Test]
	public void LocalSnapshot_BindsWhenPresent() {
		if (!Directory.Exists(QwenVisualHarness.DefaultLocalSnapshot))
			Assert.Ignore("R4 snapshot not on this machine");
		var bind = QwenVisualHarness.BindLocal();
		Assert.That(bind.Ok, Is.True, bind.Error);
		Assert.That(bind.SafetensorShards, Is.GreaterThan(0));
		Assert.That(bind.WeightsLoaded, Is.False);
		Assert.That(bind.HubDownloadAttempted, Is.False);
	}
}
