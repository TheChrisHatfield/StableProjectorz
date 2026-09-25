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
		Assert.That(src, Does.Contain("needRestartForShow = wantShow && localWebUi && !_lastWebUiLaunchedWithVisibleConsole"),
			"Show Black box must relaunch when this session launched hidden");
		Assert.That(src, Does.Contain("needRestartForHide = !wantShow && localWebUi && _lastWebUiLaunchedWithVisibleConsole"),
			"Hide Black box must relaunch when this session launched with a visible console");
		Assert.That(src, Does.Contain("spz_webui_show_console.bat"));
		Assert.That(src, Does.Contain("RunVisibleConsoleBat"),
			"show must open a conhost black box whose PID stays alive for hide");
		Assert.That(src, Does.Contain("KillTitledConsoles"));
		Assert.That(src, Does.Contain("Black box toggle needs a LaunchWebUIBatFile"));
		Assert.That(src, Does.Not.Contain("needRestartForHide = !wantShow && _lastWebUiLaunchedWithVisibleConsole && liveWebUi && touched == 0"));
		Assert.That(src, Does.Not.Contain("needRestartForShow = wantShow && localWebUi;"),
			"unconditional show restart would kill a already-visible WebUI on every deferred retry");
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
		Assert.That(body, Does.Contain("needRestartForShow = wantShow && serverAlive && !_pythonServerStartedWithVisibleConsole"),
			"Show Black box must relaunch when the add-on server was started hidden");
		Assert.That(body, Does.Contain("needRestartForHide = !wantShow && serverAlive && _pythonServerStartedWithVisibleConsole"),
			"Hide Black box must relaunch when the add-on server was started visible");
		Assert.That(body, Does.Not.Contain("needRestartForShow = wantShow && serverAlive;"),
			"unconditional show restart would kill an already-visible add-on server on every deferred retry");
		Assert.That(src, Does.Contain("spz_addon_show_console.bat"));
		Assert.That(src, Does.Contain("spz_addon_editor_show_console.bat"));
		Assert.That(src, Does.Contain("KillTitledConsoles(\"SPZ Add-on\")"));
		Assert.That(src, Does.Contain("StartRequestLoadEnabledAddonsAfterDelay"));
		Assert.That(src, Does.Contain("_requestLoadEnabledAddonsCrtn"));
	}

	[Test]
	public void StartExternalProcess_CanToggleWindowsForLivePids() {
		string src = Read("Assets", "_gm", "_Core", "IO", "IL2cppStartProcess", "StartExternalProcess.cs");
		Assert.That(src, Does.Contain("TrySetWindowsVisibleForProcessIds"));
		Assert.That(src, Does.Contain("ShowWindow"));
		Assert.That(src, Does.Contain("EnumWindows"));
		Assert.That(src, Does.Contain("MonoPInvokeCallback(typeof(EnumWindowsProc))"),
			"IL2CPP cannot marshal EnumWindows lambdas; auto-launch dies on KillTitledConsoles");
		Assert.That(src, Does.Not.Contain("EnumWindows(("));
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
		Assert.That(src, Does.Contain("RunVisibleConsoleBat"));
		Assert.That(src, Does.Contain("conhost.exe"));
		Assert.That(src, Does.Contain("KillConsoleOwnerTree"));
		Assert.That(src, Does.Contain("KillTitledConsoles"));
		Assert.That(src, Does.Contain("IsSafeConsoleKillExe"));
		int killAt = src.IndexOf("static bool IsSafeConsoleKillExe", System.StringComparison.Ordinal);
		Assert.That(killAt, Is.GreaterThanOrEqualTo(0));
		string killBody = src.Substring(killAt, Math.Min(500, src.Length - killAt));
		Assert.That(killBody, Does.Contain("WindowsTerminal"));
		Assert.That(killBody, Does.Contain("return false"));
		int findAt = src.IndexOf("static uint FindConsoleOwnerPid", System.StringComparison.Ordinal);
		Assert.That(findAt, Is.GreaterThanOrEqualTo(0));
		int findEnd = src.IndexOf("static bool IsSafeConsoleKillExe", findAt, System.StringComparison.Ordinal);
		Assert.That(findEnd, Is.GreaterThan(findAt));
		string findBody = src.Substring(findAt, findEnd - findAt);
		Assert.That(findBody, Does.Contain("return best;"),
			"must not fall back to Windows Terminal / explorer when no safe console owner is found");
		Assert.That(findBody, Does.Not.Contain("return best != 0 ? best : processId"));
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
