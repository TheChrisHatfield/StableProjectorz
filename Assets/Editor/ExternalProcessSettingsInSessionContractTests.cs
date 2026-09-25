using System;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Settings → Show external process windows / Open WebUI in browser must apply in-session
/// (PlayerPrefs + live apply), not only after restarting StableProjectorz.
/// </summary>
public sealed class ExternalProcessSettingsInSessionContractTests {
	static string Read(params string[] parts) {
		return File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));
	}

	[Test]
	public void SettingsMgr_WiresInSessionApply_OnExternalWindowsAndBrowserToggles() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("_settingsInSessionApplyEnabled"));
		Assert.That(src, Does.Contain("LaunchWebUIBatFile.ApplyExternalProcessWindowsSettingInSession"));
		Assert.That(src, Does.Contain("LaunchWebUIBatFile.ApplyOpenBrowserSettingInSession"));
		Assert.That(src, Does.Contain("_settingsInSessionApplyEnabled = true"));
		Assert.That(src, Does.Contain("ResetSettingsMgrStatics"));
	}

	[Test]
	public void LaunchWebUI_HasInSessionApply_ForBrowserAndExternalWindows() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain("ApplyOpenBrowserSettingInSession"));
		Assert.That(src, Does.Contain("ApplyExternalProcessWindowsSettingInSession"));
		Assert.That(src, Does.Contain("OpenWebUiInBrowserNow"));
		Assert.That(src, Does.Contain("_lastWebUiLaunchedWithVisibleConsole"));
		Assert.That(src, Does.Contain("needRestartForHide"));
		Assert.That(src, Does.Contain("needRestartForShow = wantShow && liveWebUi && !_lastWebUiLaunchedWithVisibleConsole"),
			"a hidden CREATE_NO_WINDOW WebUI must relaunch in-session when Show Black box turns on");
		Assert.That(src, Does.Contain("A1111_IP_AND_PORT"));
		Assert.That(src, Does.Contain("ResetLaunchWebUiStatics"));
		Assert.That(src, Does.Contain("isGeneratingPaused"));
		int openAt = src.IndexOf("void ApplyOpenBrowserSettingInSession", System.StringComparison.Ordinal);
		int windowsAt = src.IndexOf("void ApplyExternalProcessWindowsSettingInSession", openAt, System.StringComparison.Ordinal);
		Assert.That(openAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(windowsAt, Is.GreaterThan(openAt));
		string browserApply = src.Substring(openAt, windowsAt - openAt);
		Assert.That(browserApply, Does.Contain("is_sd_connected"));
		Assert.That(browserApply, Does.Not.Contain("TryGetListeningPidsOnPort"),
			"browser toggle must not block the main thread on netstat");
		// Ready path must honor live prefs (toggle during wait).
		int i = src.IndexOf("void TryOpenBrowserWhenReady()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int j = src.IndexOf("void OpenWebUiInBrowserNow()", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("WebUI_OpenBrowserOnStartup"));
	}

	[Test]
	public void AddonMgr_HasInSessionExternalWindowsApply() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs");
		Assert.That(src, Does.Contain("ApplyExternalProcessWindowsSettingInSession"));
		Assert.That(src, Does.Contain("TryGetListeningPidsOnPort"));
		// Visibility restart must reload enabled add-ons (new Python process is empty).
		int i = src.IndexOf("public void ApplyExternalProcessWindowsSettingInSession", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int j = src.IndexOf("OnPythonStdout_LogToUnity", i, System.StringComparison.Ordinal);
		if (j < 0) j = Math.Min(src.Length, i + 2500);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("RequestLoadEnabledAddonsAfterDelay"));
		Assert.That(body, Does.Contain("pids.Add((uint)_pythonProcess.Id)"),
			"Editor Python process must be in the live window set, not only the HTTP listener list");
		Assert.That(body, Does.Contain("_pythonServerStartedWithVisibleConsole"));
		Assert.That(body, Does.Contain("needRestartForHide"));
		Assert.That(body, Does.Contain("needRestartForShow = wantShow && serverAlive && !_pythonServerStartedWithVisibleConsole"),
			"a hidden add-on Python server must relaunch in-session when Show Black box turns on");
		Assert.That(src, Does.Contain("StartRequestLoadEnabledAddonsAfterDelay"));
		Assert.That(src, Does.Contain("_requestLoadEnabledAddonsCrtn"));
	}

	[Test]
	public void StartExternalProcess_CanToggleWindowsForLivePids() {
		string src = Read("Assets", "_gm", "_Core", "IO", "IL2cppStartProcess", "StartExternalProcess.cs");
		Assert.That(src, Does.Contain("TrySetWindowsVisibleForProcessIds"));
		Assert.That(src, Does.Contain("ShowWindow"));
		Assert.That(src, Does.Contain("EnumWindows"));
		// Must not treat ShowWindow's BOOL (was-visible) as success — that false-triggers WebUI relaunch.
		int i = src.IndexOf("TrySetWindowsVisibleForProcessIds", System.StringComparison.Ordinal);
		int j = src.IndexOf("public static bool WaitForProcessExit", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("was previously visible"));
		Assert.That(body, Does.Not.Contain("if (ShowWindow(hWnd, showCmd))"));
		Assert.That(body, Does.Contain("TrySetAttachedConsolesVisible"),
			"black-box CMD is owned by conhost — EnumWindows on python/cmd PID does not hide or show it");
		Assert.That(body, Does.Contain("ExpandWithRelatedConsolePids"));
		Assert.That(body, Does.Contain("conhost"));
		Assert.That(body, Does.Contain("AttachConsole"));
		Assert.That(body, Does.Contain("FreeConsole()"));
		Assert.That(body, Does.Contain("ConsoleWindowClass"));
		Assert.That(body, Does.Contain("if (changed == 0)"));
	}

	[Test]
	public void SettingsUi_SyncsBrowserToggleFromPrefs_LikeExternalWindows() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_UI.cs");
		int i = src.IndexOf("Settings:set_webUiOpenBrowserOnStartup", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int j = src.IndexOf("Settings:set_sd_strictMaskIsolation", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("WebUI_OpenBrowserOnStartup"));
		Assert.That(body, Does.Contain("SetIsOnWithoutNotify"));
	}
}
