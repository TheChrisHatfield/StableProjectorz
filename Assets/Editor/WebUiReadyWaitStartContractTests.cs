using System.IO;
using NUnit.Framework;

/// <summary>
/// The WebUI ready wait shows a loading sticky and holds the model catalogs before the coroutine
/// starts. If that coroutine cannot start, both used to stay stuck.
/// </summary>
public sealed class WebUiReadyWaitStartContractTests {

	[Test]
	public void ReadyWait_ReleasesCatalogsWhenTheCoroutineCannotStart() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs"));
		int start = src.IndexOf("_waitForWebUiReady_crtn = StartCoroutine(WaitForWebUiReadyCoroutine())");
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(start, 450);
		int nullAt = body.IndexOf("if (_waitForWebUiReady_crtn == null)");
		int clearAt = body.IndexOf("ClearSdLoadingNotification");
		int releaseAt = body.IndexOf("ReleaseSdCatalogs()");
		Assert.That(nullAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(clearAt, Is.GreaterThan(nullAt));
		Assert.That(releaseAt, Is.GreaterThan(clearAt));
	}

	[Test]
	public void ManualLaunch_StopsPriorReadyWaitBeforeSearchingTheBat() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs"));
		int method = src.IndexOf("public bool LaunchWebui_Manually(");
		int search = src.IndexOf("string filePath = GetWebuiFilePath", method);
		Assert.That(method, Is.GreaterThanOrEqualTo(0));
		Assert.That(search, Is.GreaterThan(method));
		string prelude = src.Substring(method, search - method);
		Assert.That(prelude, Does.Contain("StopWebUiReadyWait()"));
	}
}
