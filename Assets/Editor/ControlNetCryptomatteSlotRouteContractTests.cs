using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Cryptomatte what-to-send is a Forge ControlNet image source (clown preview PNG).
/// </summary>
public sealed class ControlNetCryptomatteSlotRouteContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Enum_AndMenu_ExposeCryptomatteOnEverySlot() {
		string display = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		Assert.That(display, Does.Contain("CustomFile, Cryptomatte"));
		Assert.That(display, Does.Contain("EnsureCryptomatteSendToggle"));
		Assert.That(display, Does.Contain("WhatImageToSend_CTRLNET.Cryptomatte"));
		Assert.That(display, Does.Contain("tmp.text = \"Cryptomatte\""));
		Assert.That(display, Does.Contain("EnsureCryptomatteSendToggle()"));
		string perms = Read("Assets", "_gm", "Features", "Camera", "Logic", "UserCameras_Permissions.cs");
		Assert.That(perms, Does.Contain("WhatImageToSend_CTRLNET.Cryptomatte"));
	}

	[Test]
	public void GetArgs_SendsForgeRgbFromClownPreview() {
		string unit = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(unit, Does.Not.Contain("C=6 / EXR onto CryptoFluxControlNet"));
		Assert.That(unit, Does.Contain("GetCryptomattePreview_disposableCpy"));
		Assert.That(unit, Does.Contain("WhatImageToSend_CTRLNET.Cryptomatte"));
		Assert.That(unit, Does.Contain("IsCryptomatteWhatToSend"));
		Assert.That(unit, Does.Contain("InstantX / Fun-Union / Anima mesh-depth is not sent from a Cryptomatte slot"));
		Assert.That(unit, Does.Contain("RefreshSlotHeader"));
		Assert.That(unit, Does.Contain(" · Cryptomatte"));
		Assert.That(unit, Does.Contain("!IsCryptomatteWhatToSend()"));
		string display = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		Assert.That(display, Does.Contain("GetCryptomattePreview_disposableCpy"));
		string list = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(list, Does.Contain("AppendCryptomatteSlotRoutes"));
		Assert.That(list, Does.Contain("FanOutCameraPacks"));
		Assert.That(list, Does.Contain("WrittenExrFilesStillOnDisk"));
		Assert.That(list, Does.Contain("ArmKleinStructureIntentWithoutWipingCryptomatte"));
		Assert.That(list, Does.Contain("if (u.IsCryptomatteWhatToSend()) continue"));
		Assert.That(list, Does.Contain("FirstNonCryptomatteUnit"));
		Assert.That(list, Does.Not.Contain("cryptoUnit.TrySetWhatImageToSend(WhatImageToSend_CTRLNET.Depth"),
			"Flux heal must not steal Cryptomatte slots onto InstantX Depth");
		Assert.That(list, Does.Contain("only the first"));
		Assert.That(list, Does.Contain("intermediates.cryptomatteSlots = null"));
		string fast = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(fast, Does.Contain("unit_index out of range"));
		string sl = Read("Assets", "_gm", "Features", "Save Load Import Export", "SerializationObjects.cs");
		Assert.That(sl, Does.Contain("List<CryptomatteSlotRoute> cryptomatteSlots"));
		string payloads = Read("Assets", "_gm", "Features", "StableDiffusion", "Serialization", "SD_JSON_Payloads.cs");
		Assert.That(payloads, Does.Contain("class CryptomatteSlotRoute"));
		Assert.That(payloads, Does.Contain("MaxPacksOnOneNode = 6"));
		Assert.That(payloads, Does.Contain("FanOutCameraPacks"));
		string maker = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(maker, Does.Contain("AppendCryptomatteSlotRoutes(intermediates_)"));
		string agent = Read("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs");
		Assert.That(agent, Does.Contain("CustomFile|Cryptomatte. CustomFile does not open a file picker"));
	}

	[Test]
	public void AgentAndSocket_AcceptCryptomatteWhatToSend() {
		const string expected =
			"what_to_send must be None|Depth|Normals|VertexColors|ContentCam|CustomFile|Cryptomatte";
		Assert.That(Read("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"), Does.Contain(expected));
		Assert.That(Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"), Does.Contain(expected));
	}

	[Test]
	public void Byproducts_Clone_DeepCopiesRoutes() {
		var intermediates = new SD_GenRequestArgs_byproducts();
		intermediates.AddCryptomatteSlot(new CryptomatteSlotRoute {
			unitIndex = 3,
			packIndex = 2,
			strength = 0.7f,
			startPercent = 0.1f,
			endPercent = 0.9f,
			exrFiles = new[] { "a.exr", "b.exr" },
			previewPath = "preview.png",
			modelPath = "none",
		});
		var clone = intermediates.Clone();
		clone.cryptomatteSlots[0].unitIndex = 9;
		clone.cryptomatteSlots[0].exrFiles[0] = "mutated.exr";
		Assert.That(intermediates.cryptomatteSlots[0].unitIndex, Is.EqualTo(3));
		Assert.That(intermediates.cryptomatteSlots[0].exrFiles[0], Is.EqualTo("a.exr"));
		clone.cryptomatteSlots.Add(new CryptomatteSlotRoute { unitIndex = 0 });
		Assert.That(intermediates.cryptomatteSlots.Count, Is.EqualTo(1));
	}

	[Test]
	public void FanOut_OneSlot_ManyCameras_IsOnePackPerExr() {
		var donors = new List<CryptomatteSlotRoute> {
			new CryptomatteSlotRoute { unitIndex = 2, strength = 0.4f },
		};
		string[] exrs = { "cryptomatte_cam0.exr", "cryptomatte_cam1.exr", "cryptomatte_cam2.exr" };
		var packs = CryptomatteSlotRoute.FanOutCameraPacks(donors, exrs);
		Assert.That(packs.Count, Is.EqualTo(3));
		Assert.That(packs[0].packIndex, Is.EqualTo(1));
		Assert.That(packs[1].packIndex, Is.EqualTo(2));
		Assert.That(packs[2].packIndex, Is.EqualTo(3));
		Assert.That(packs[0].unitIndex, Is.EqualTo(2));
		Assert.That(packs[2].unitIndex, Is.EqualTo(2));
		Assert.That(packs[1].exrFiles, Is.EqualTo(new[] { "cryptomatte_cam1.exr" }));
		Assert.That(packs[0].strength, Is.EqualTo(0.4f));
	}

	[Test]
	public void FanOut_CapsAtSix_AndSplitsAcrossSlots() {
		var donors = new List<CryptomatteSlotRoute> {
			new CryptomatteSlotRoute { unitIndex = 0, strength = 0.3f },
			new CryptomatteSlotRoute { unitIndex = 4, strength = 0.9f },
		};
		var exrs = new string[7];
		for (int i = 0; i < exrs.Length; i++)
			exrs[i] = "cam" + i + ".exr";
		var packs = CryptomatteSlotRoute.FanOutCameraPacks(donors, exrs);
		Assert.That(packs.Count, Is.EqualTo(CryptomatteSlotRoute.MaxPacksOnOneNode));
		Assert.That(packs[0].unitIndex, Is.EqualTo(0));
		Assert.That(packs[1].unitIndex, Is.EqualTo(4));
		Assert.That(packs[5].unitIndex, Is.EqualTo(4));
		Assert.That(packs[5].packIndex, Is.EqualTo(6));
		Assert.That(packs[1].strength, Is.EqualTo(donors[0].strength));
	}

	[Test]
	public void FanOut_NoExrs_StillRecordsArmedSlots() {
		var donors = new List<CryptomatteSlotRoute> {
			new CryptomatteSlotRoute { unitIndex = 1 },
			new CryptomatteSlotRoute { unitIndex = 3 },
		};
		var packs = CryptomatteSlotRoute.FanOutCameraPacks(donors, Array.Empty<string>());
		Assert.That(packs.Count, Is.EqualTo(2));
		Assert.That(packs[0].packIndex, Is.EqualTo(1));
		Assert.That(packs[1].unitIndex, Is.EqualTo(3));
		Assert.That(packs[0].exrFiles, Is.Empty);
	}
}
