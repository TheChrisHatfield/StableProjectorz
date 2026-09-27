using System.IO;
using NUnit.Framework;

/// <summary>
/// Static C# events survive the subscriber. Each owner must drop its handler on destroy.
/// </summary>
public sealed class HuntLoop51StaticTeardownContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ReduceFps_UnsubscribesGenerate() {
		string src = Read("Assets", "_gm", "Features", "Settings", "ReduceFPS_Toggle_UI.cs");
		Assert.That(src, Does.Contain("GenerateButtons_UI._Act_OnGenerate_started -= OnStartedGenerate"));
		Assert.That(src, Does.Contain("GenerateButtons_UI._Act_OnGenerate_finished -= OnStoppedGenerate"));
	}

	[Test]
	public void Upscalers_UnsubscribesOptionsAmendAndClearsInstance() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(src, Does.Contain("Act_onWillSendOptions_AmmendPlz -= OnWillSendOptions_AmmendPlz"));
		Assert.That(src, Does.Contain("if (instance == this) instance = null"));
	}

	[Test]
	public void InpaintMaskVisualizer_UnsubscribesUpdate() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskVisualizer_UI.cs");
		Assert.That(src, Does.Contain("show_inpaintScreenMask -= OnUpdate"));
	}

	[Test]
	public void SceneResolution_UnsubscribesImg2ImgAndComposite() {
		string src = Read("Assets", "_gm", "Features", "Settings", "SceneResolution_MGR.cs");
		Assert.That(src, Does.Contain("_Act_img2img_willRequest -= OnWillRequest_img2img"));
		Assert.That(src, Does.Contain("_onWillMake_FinalCompositeImg -= OnWillMake_FinalCompositeImg"));
		Assert.That(src, Does.Contain("_onMade_FinalCompositeImg -= OnMade_FinalCompositeImg"));
	}

	[Test]
	public void MainViewport_UnsubscribesRibbonSettings() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs");
		Assert.That(src, Does.Contain("_Act_viewportInCenterChanged -= OnSettings_ViewportInCenter"));
		Assert.That(src, Does.Contain("_Act_verticalRibbonsSwapped -= OnSettings_VerticalRibbonsSwapped"));
	}

	[Test]
	public void PressureMode_UnsubscribesRibbonSwap() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_PressureMode.cs");
		Assert.That(src, Does.Contain("_Act_verticalRibbonsSwapped -= OnSettings_ToolRibbonSwapped"));
	}

	[Test]
	public void Gen3DDirection_UnsubscribesStrokeEnd() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "Gen3D_BrushRibbon_UI_Direction.cs");
		Assert.That(src, Does.Contain("Background_Painter.Act_OnPaintStrokeEnd -= OnBrushStrokeEnd"));
	}

	[Test]
	public void TextPrompts_UnsubscribesWorkbenchAndTextSize() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs");
		Assert.That(src, Does.Contain("MouseWorkbench_Prompt.Act_onTextTyped -= OnViewportContextPromptChanged"));
		Assert.That(src, Does.Contain("Settings_MGR._Act_onTextSize -= OnChanged_textSize"));
		Assert.That(src, Does.Contain("if (Settings_MGR.instance != null)"));
	}

	[Test]
	public void IconPicture_NullGuardsHubWhileGenerating() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
	}
}
