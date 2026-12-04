using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Close path must never lock the app open: a missing confirm popup blocks quit only during boot,
/// and the force-exit watchdog stays the last resort.
/// </summary>
public sealed class ExitTheProgramContractTests {

	static string ReadExitSource() {
		string path = Path.Combine(Application.dataPath, "_gm/_Core/System/ExitTheProgram_MGR.cs");
		Assert.That(File.Exists(path), Is.True, "Missing source file: " + path);
		return File.ReadAllText(path);
	}

	[Test]
	public void MissingPopup_BlocksQuitOnlyDuringBootGrace() {
		string body = ReadExitSource();
		Assert.That(body, Does.Contain("PopupMissingBootGraceSec"),
			"Missing-popup block must be bounded by a boot grace window.");
		Assert.That(body, Does.Contain("Time.realtimeSinceStartup - _awakeRealtime < PopupMissingBootGraceSec"),
			"Refusal must only apply inside the boot window.");
	}

	[Test]
	public void MissingPopup_AfterBoot_QuitsAndArmsWatchdog() {
		string body = ReadExitSource();
		int start = body.IndexOf("quitting without the save prompt", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThan(0), "After-boot branch must exist.");
		string tail = body.Substring(start, System.Math.Min(260, body.Length - start));
		Assert.That(tail, Does.Contain("ShutdownAddonApiBeforeQuit();"));
		Assert.That(tail, Does.Contain("ArmForceExitWatchdog();"));
		Assert.That(tail, Does.Contain("return true;"));
	}

	/// <summary>Body of one method: from its signature to the next member declaration (or end of file).</summary>
	static string MethodSlice(string source, string signature, string nextMemberMarker) {
		int start = source.IndexOf(signature, System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThan(0), "Missing signature: " + signature);
		int end = source.IndexOf(nextMemberMarker, start + signature.Length, System.StringComparison.Ordinal);
		if (end < 0) end = source.Length;
		return source.Substring(start, end - start);
	}

	[Test]
	public void Forge_StopsOnTrueClose_NotOnRestartWithAddons() {
		string exit = ReadExitSource();
		Assert.That(exit, Does.Contain("StopForgeForTrueClose();"));
		string confirm = MethodSlice(exit, "void OnExitConfirm()", "void OnExitCanceled()");
		Assert.That(confirm, Does.Contain("StopForgeForTrueClose();"),
			"User-confirmed close (and the forced-close path that reuses it) must stop Forge.");

		string addon = File.ReadAllText(Path.Combine(Application.dataPath, "_gm/Features/AddonSystem/Addon_MGR.cs"));
		string shutdownBody = MethodSlice(addon, "public static void ShutdownAddonApiBeforeQuit", "public static bool IsAddonApiShuttingDown");
		Assert.That(shutdownBody, Does.Not.Contain("StopTrackedWebUiForAppQuit"),
			"Shared add-on shutdown is also used by restart-with-add-ons; Forge must not stop there.");
	}

	[Test]
	public void Quit_ForgeStop_DoesNotBlockOnProcessExit() {
		string launch = File.ReadAllText(Path.Combine(Application.dataPath, "_gm/Features/StableDiffusion/Webui/Launch_WebUI_bat_File.cs"));
		string body = MethodSlice(launch, "public static void StopTrackedWebUiForAppQuit", "public static void SetLastLaunchedWebUiPid");
		Assert.That(body, Does.Not.Contain("WaitForProcessExit"),
			"Quit path must not wait: shutdown runs under the 4 s force-exit watchdog.");
		Assert.That(body, Does.Not.Contain("TryKillProcessesOnPort"),
			"Quit path must not port-sweep: it could kill a process the app did not start.");
	}}
