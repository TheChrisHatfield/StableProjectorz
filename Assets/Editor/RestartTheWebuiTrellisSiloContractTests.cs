using System.IO;
using NUnit.Framework;

/// <summary>
/// 3D SERV must launch the Gen3D bat and wait on Trellis /ping — not Forge's
/// "Diffusion model is loading" toast (download-manager-2 SERV silo).
/// </summary>
public sealed class RestartTheWebuiTrellisSiloContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TrellisClick_DoesNotUseForgeLaunchHelpersOrDiffusionToast() {
		string trellis = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui_Trellis.cs");
		Assert.That(trellis, Does.Contain("UsesSdWebuiLaunchHelpers => false"));
		Assert.That(trellis, Does.Contain("Connection_MGR.is_3d_connected"));
		Assert.That(trellis, Does.Contain("3D generator is loading"));
		Assert.That(trellis, Does.Contain("3D generator is ready."));
		Assert.That(trellis, Does.Not.Contain("NotifyWebUiLaunchStarted"));
		Assert.That(trellis, Does.Not.Contain("GetWebuiFilePathStatic"));
		Assert.That(trellis, Does.Not.Contain("TryCloseLastLaunchedWebUi"));
		Assert.That(trellis, Does.Not.Contain("GetLaunchPathWithGpuSetting"));
		Assert.That(trellis, Does.Not.Contain("SetLastLaunchedWebUiPid"));
		Assert.That(trellis, Does.Not.Contain("Diffusion model is loading"));
		Assert.That(trellis, Does.Not.Contain("is_sd_connected"));
		Assert.That(trellis, Does.Contain("ScanInstalledSpzPacks"));
		Assert.That(trellis, Does.Contain("OnPackPicked"));
		Assert.That(trellis, Does.Contain("_launchArmed"));
		Assert.That(trellis, Does.Contain("protected override void OnStartWebuiButton()"));
		Assert.That(trellis, Does.Contain("base.OnStartWebuiButton()"));
		Assert.That(trellis, Does.Not.Contain("RemoveListener(OnStartWebuiButton)"));
		Assert.That(trellis, Does.Contain("PlacePickerUnderChip"));
		Assert.That(trellis, Does.Contain("ignoreLayout"));
		Assert.That(trellis, Does.Contain("ForceRebuildLayoutImmediate"));
	}

	[Test]
	public void SdServClick_StillStartsDiffusionWait_AndGatesForgeHelpers() {
		string restart = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		Assert.That(restart, Does.Contain("protected virtual bool UsesSdWebuiLaunchHelpers => true"));
		Assert.That(restart, Does.Contain("if (UsesSdWebuiLaunchHelpers && !File.Exists(full_path))"));
		Assert.That(restart, Does.Contain("GetWebuiFilePathStatic"));
		Assert.That(restart, Does.Contain("if (UsesSdWebuiLaunchHelpers)"));
		Assert.That(restart, Does.Contain("TryCloseLastLaunchedWebUi"));
		Assert.That(restart, Does.Contain("GetLaunchPathWithGpuSetting"));
		Assert.That(restart, Does.Contain("NotifyWebUiLaunchStarted"));
		Assert.That(restart, Does.Contain("protected virtual void OnProcessStarted"));
		Assert.That(restart, Does.Contain("Filename-only parent walk is SD SERV only"));
		Assert.That(restart, Does.Contain("if (UsesSdWebuiLaunchHelpers && !File.Exists(full_path))"));
	}
}
