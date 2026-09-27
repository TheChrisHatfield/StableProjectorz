using System.IO;
using NUnit.Framework;

/// <summary>
/// Reading <c>StableDiffusion_Hub.instance._generating</c> throws when the hub is not in the scene yet.
/// Missing hub means not generating.
/// </summary>
public sealed class HuntLoop51HubNullContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Fetchers_SkipOnlyWhenHubIsGenerating() {
		Assert.That(Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "StableDiffusion", "SD_SysInfo_MGR.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Samplers.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
	}

	[Test]
	public void IconDelete_DoesNotThrowWhenHubMissing() {
		Assert.That(Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs"),
			Does.Contain("StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating"));
		Assert.That(Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Header", "Art_IconList_Header.cs"),
			Does.Contain("StableDiffusion_Hub.instance == null || StableDiffusion_Hub.instance._generating==false"));
	}
}
