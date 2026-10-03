using System;
using NUnit.Framework;
using spz;

/// <summary>
/// forge-neo-swap Phase B / R3: Neo has no /controlnet/settings — unit count must not stay 0.
/// </summary>
public sealed class ForgeNeoSwapCtrlNetUnitCountTests {

	[Test]
	public void Resolve_PrefersSettingsWhenPositive() {
		Assert.That(
			SD_ControlNetsList_UI.ResolveCtrlNetUnitCount(settingsOk: true, settingsUnits: 4, sysinfoUnits: 2, existingUnits: 1),
			Is.EqualTo(4));
	}

	[Test]
	public void Resolve_SettingsZeroFallsThroughToSysinfo() {
		Assert.That(
			SD_ControlNetsList_UI.ResolveCtrlNetUnitCount(settingsOk: true, settingsUnits: 0, sysinfoUnits: 5, existingUnits: 0),
			Is.EqualTo(5));
	}

	[Test]
	public void Resolve_SettingsMissingUsesSysinfo() {
		Assert.That(
			SD_ControlNetsList_UI.ResolveCtrlNetUnitCount(settingsOk: false, settingsUnits: 0, sysinfoUnits: 3, existingUnits: 0),
			Is.EqualTo(3));
	}

	[Test]
	public void Resolve_KeepsExistingWhenSysinfoStillZero() {
		Assert.That(
			SD_ControlNetsList_UI.ResolveCtrlNetUnitCount(settingsOk: false, settingsUnits: 0, sysinfoUnits: 0, existingUnits: 2),
			Is.EqualTo(2));
	}

	[Test]
	public void Resolve_UsesNeoDefaultWhenUnknown() {
		Assert.That(SD_ControlNetsList_UI.DefaultCtrlNetUnitCountWhenUnknown, Is.EqualTo(3));
		Assert.That(
			SD_ControlNetsList_UI.ResolveCtrlNetUnitCount(settingsOk: false, settingsUnits: 0, sysinfoUnits: 0, existingUnits: 0),
			Is.EqualTo(3),
			"Neo settings-404 + empty sysinfo must not leave Gen Art with zero CN units.");
	}

	[Test]
	public void DefaultDisplayedSlots_AreTwoAboveForgeDefault() {
		Assert.That(SD_ControlNetsList_UI.DefaultDisplayedControlNetUnitCount, Is.EqualTo(5));
		Assert.That(
			SD_ControlNetsList_UI.ResolveWantedUnitCount(
				hostCount: SD_ControlNetsList_UI.DefaultCtrlNetUnitCountWhenUnknown,
				userMinimum: SD_ControlNetsList_UI.DefaultDisplayedControlNetUnitCount),
			Is.EqualTo(5));
	}

	[Test]
	public void ResolveWanted_FollowsHostWhenUserHasNoFloor() {
		Assert.That(SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 3, userMinimum: 0), Is.EqualTo(3));
	}

	[Test]
	public void ResolveWanted_KeepsUserSlotsWhenHostIsSmaller() {
		Assert.That(SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 3, userMinimum: 5), Is.EqualTo(5));
	}

	[Test]
	public void ResolveWanted_GrowsWhenHostExceedsUserFloor() {
		Assert.That(SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 8, userMinimum: 5), Is.EqualTo(8));
	}

	[Test]
	public void ResolveWanted_UserCeilingStopsHostFromRestoringARemovedSlot() {
		Assert.That(
			SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 8, userMinimum: 5, userCeiling: 6),
			Is.EqualTo(6));
		Assert.That(
			SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 8, userMinimum: 5, userCeiling: 5),
			Is.EqualTo(5));
	}

	[Test]
	public void CanRemove_OnlySlotsPastTheDefaultFive() {
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(0, 5), Is.False);
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(4, 5), Is.False);
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(4, 7), Is.False);
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(5, 7), Is.True);
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(6, 7), Is.True);
		Assert.That(SD_ControlNetsList_UI.CanRemoveControlNetSlot(7, 7), Is.False);
	}

	[Test]
	public void ResolveWanted_CapsAtForgeSliderMax() {
		Assert.That(SD_ControlNetsList_UI.MaxControlNetUnitCount, Is.EqualTo(10));
		Assert.That(SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: 12, userMinimum: 5), Is.EqualTo(10));
		Assert.That(SD_ControlNetsList_UI.ClampControlNetUnitCount(14), Is.EqualTo(10));
	}

	[Test]
	public void RaiseForgeConfig_SetsStockThreeToFive_AndCapsAboveTen() {
		string raised = SD_ControlNetsList_UI.RaiseForgeConfigUnitCount(
			"{ \"control_net_unit_count\": 3 }", out bool changed);
		Assert.That(changed, Is.True);
		Assert.That(raised, Does.Contain("\"control_net_unit_count\": 5"));

		string kept = SD_ControlNetsList_UI.RaiseForgeConfigUnitCount(
			"{ \"control_net_unit_count\": 8 }", out bool keptChanged);
		Assert.That(keptChanged, Is.False);

		string capped = SD_ControlNetsList_UI.RaiseForgeConfigUnitCount(
			"{ \"control_net_unit_count\": 12, \"control_net_max_models_num\": 12 }", out bool capChanged);
		Assert.That(capChanged, Is.True);
		Assert.That(capped, Does.Contain("\"control_net_unit_count\": 10"));
		Assert.That(capped, Does.Contain("\"control_net_max_models_num\": 10"));

		string junk = SD_ControlNetsList_UI.RaiseForgeConfigUnitCount("{ not json", out bool junkChanged);
		Assert.That(junkChanged, Is.False);
		Assert.That(junk, Is.EqualTo("{ not json"));
	}

	[Test]
	public void ResolveWanted_TreatsNegativesAsZero() {
		Assert.That(SD_ControlNetsList_UI.ResolveWantedUnitCount(hostCount: -1, userMinimum: -4), Is.EqualTo(0));
	}

	[Test]
	public void Source_AddSlotSurvivesHostFetch() {
		string path = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		string src = System.IO.File.ReadAllText(path);
		Assert.That(src, Does.Contain("AddUserControlNetSlot"));
		Assert.That(src, Does.Contain("ResolveWantedUnitCount(num_ctrlnetUnits, _userMinimumUnitCount, _userSlotCeiling)"));
		Assert.That(src, Does.Contain("ClampControlNetUnitCount(unitsSL.Count)"));
		Assert.That(src, Does.Contain("MaxControlNetUnitCount"));
		Assert.That(src, Does.Contain("_userMinimumUnitCount = DefaultDisplayedControlNetUnitCount"));
		Assert.That(src, Does.Contain("RemoveUserControlNetSlot"));
		Assert.That(src, Does.Contain("CanRemoveControlNetSlot"));
		Assert.That(src, Does.Contain("_userSlotCeiling"));

		string thumbs = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnits_ThumbsList_UI.cs");
		string thumbsSrc = System.IO.File.ReadAllText(thumbs);
		Assert.That(thumbsSrc, Does.Contain("EnsureAddControlNetSlotButton"));
		Assert.That(thumbsSrc, Does.Contain("ApplyAddControlNetSlotButtonChrome"));

		string unit = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		string unitSrc = System.IO.File.ReadAllText(unit);
		Assert.That(unitSrc, Does.Contain("tmp.text = \"x\""));
		Assert.That(unitSrc, Does.Not.Contain("tmp.text = \"−\""));
		Assert.That(unitSrc, Does.Not.Contain("0.45f, 0.22f, 0.18f"));
		Assert.That(unitSrc, Does.Contain("sizeDelta = new Vector2(22f, 22f)"));
		int leave = unitSrc.IndexOf("Restore can replay a snapshotted full-bar remove face.", StringComparison.Ordinal);
		int leaveReturn = leave >= 0 ? unitSrc.IndexOf("return;", leave, StringComparison.Ordinal) : -1;
		Assert.That(leave, Is.GreaterThanOrEqualTo(0));
		Assert.That(leaveReturn, Is.GreaterThan(leave));
		Assert.That(unitSrc.IndexOf("EnsureRemoveSlotButton();", leave, StringComparison.Ordinal), Is.LessThan(leaveReturn));
	}

	[Test]
	public void Source_InstantCloseDoesNotSquashNewSlot() {
		string path = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "UI (reusable)", "Resizing the UI", "CollapsableSection_UI.cs");
		string src = System.IO.File.ReadAllText(path);
		Assert.That(src, Does.Contain("if (dur <= 0f)"));
		Assert.That(src, Does.Contain("ApplyOpenCloseInstant(isOpen)"));
		Assert.That(src, Does.Contain("_contentsCanvGroup.transform.localScale = Vector3.one"));

		string thumb = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Thumb_UI.cs");
		string thumbSrc = System.IO.File.ReadAllText(thumb);
		Assert.That(thumbSrc, Does.Contain("notifyTheUnit ? 0.2f : 0f"));
	}

	[Test]
	public void Source_DocumentsNeoSettingsExpectedMiss() {
		string path = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(System.IO.File.Exists(path), Is.True);
		string src = System.IO.File.ReadAllText(path);
		Assert.That(src, Does.Contain("ResolveCtrlNetUnitCount"));
		Assert.That(src, Does.Contain("DefaultCtrlNetUnitCountWhenUnknown"));
		Assert.That(src, Does.Contain("expected on Forge Neo").Or.Contain("expected on Neo"));

		string launch = System.IO.Path.Combine(
			System.IO.Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		string launchSrc = System.IO.File.ReadAllText(launch);
		Assert.That(launchSrc, Does.Contain("EnsureForgeControlNetUnitCountDefault(workingDir, createIfMissing: true)"));
	}
}
