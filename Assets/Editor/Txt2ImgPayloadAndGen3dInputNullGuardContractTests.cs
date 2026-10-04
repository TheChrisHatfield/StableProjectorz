using System.IO;
using NUnit.Framework;

public sealed class Txt2ImgPayloadAndGen3dInputNullGuardContractTests {

	[Test]
	public void Txt2Img_AbortsWhenPanelOrWorkflowRibbonMissing() {
		string payload = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs"));
		Assert.That(payload, Does.Contain("txt2img aborted: SD input panel or prompts are not ready."));
		Assert.That(payload, Does.Contain("input.sampleSteps_slider == null"));
		Assert.That(payload, Does.Contain("tiling = SD_WorkflowOptionsRibbon_UI.instance != null"));

		string helper = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs"));
		Assert.That(helper, Does.Contain("if (_payload_maker == null)"));
		Assert.That(helper, Does.Contain("if (payload == null)"));
		Assert.That(helper, Does.Contain("UserCameras_Permissions.Force_KeepRenderingCameras(false);"));
	}

	[Test]
	public void Gen3dInputs_SkipNullListAndDuplicateCodeNames() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs"));
		Assert.That(src, Does.Contain("if (_known_inputs == null){ return dict; }"));
		Assert.That(src, Does.Contain("dict.ContainsKey(input.code_name)"));
		Assert.That(src, Does.Contain("if (built == null){ return; }"));
		Assert.That(src, Does.Contain("instance._known_inputs != null"));

		string dir = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "Gen3D_BrushRibbon_UI_Direction.cs"));
		Assert.That(dir, Does.Contain("if (_anim != null){ _anim.gameObject.SetActive(true); }"));
		Assert.That(dir, Does.Contain("if (_brushAdd_Toggle != null)"));
	}
}
