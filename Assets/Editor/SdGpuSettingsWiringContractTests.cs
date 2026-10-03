using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// SD GPU Settings must pin the nvidia-smi card via CUDA_VISIBLE_DEVICES (UUID when known).
/// Forge overwrites that variable from --gpu-device-id, so the launch wrapper must not pass that flag.
/// </summary>
public sealed class SdGpuSettingsWiringContractTests {
	static string ReadLaunch() {
		return File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs"));
	}

	[Test]
	public void GetCudaDeviceList_UsesNvidiaSmiIndexUuidAndName() {
		string src = ReadLaunch();
		Assert.That(src, Does.Contain("GetCudaDeviceListString"));
		Assert.That(src, Does.Contain("--query-gpu=index,uuid,name"));
		Assert.That(src, Does.Contain("ParseNvidiaSmiGpuCsv"));
		Assert.That(src, Does.Contain("string.IsNullOrWhiteSpace(stdout)"));
		Assert.That(src, Does.Not.Contain("Tesla T10")); // no hardcoded card names
	}

	[Test]
	public void GpuPin_UsesCudaVisibleDevices_AndDoesNotPassForgeGpuDeviceId() {
		string src = ReadLaunch();
		int i = src.IndexOf("string cudaVisibleToken", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int j = src.IndexOf("bool canDirectLaunch", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("ResolveCudaVisibleDevicesToken"));
		Assert.That(body, Does.Not.Contain("--gpu-device-id"));
		Assert.That(src, Does.Contain("CUDA_VISIBLE_DEVICES="));
		Assert.That(src, Does.Contain("CUDA_DEVICE_ORDER=PCI_BUS_ID"));
	}

	[Test]
	public void ExplicitDefaultGpu_ClearsForgeDevicePin() {
		string launch = ReadLaunch();
		Assert.That(launch, Does.Contain("ClearSdDeviceFromKnownWebuiFolders"));
		Assert.That(launch, Does.Contain("ClearSdDeviceFromForgeFolder"));
		string settings = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Settings", "Settings_MGR.cs"));
		Assert.That(settings, Does.Contain("ClearSdDeviceFromKnownWebuiFolders"));
	}

	[Test]
	public void SettingsUi_ClampsGpuInputToDiscoveredCudaCount() {
		string ui = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Settings", "Settings_UI.cs"));
		Assert.That(ui, Does.Contain("GetCudaDeviceCount"));
		Assert.That(ui, Does.Contain("SD GPU — CUDA"));
		Assert.That(ui, Does.Contain("SdGpuSwitch"));
		Assert.That(ui, Does.Contain("RefreshSdGpuChoices"));
		string launch = ReadLaunch();
		Assert.That(launch, Does.Contain("GetCudaDeviceCount"));
		Assert.That(launch, Does.Contain("ClampSdGpuSelection"));
	}

	[Test]
	public void ParseNvidiaSmi_ReadsIndexUuidAndName() {
		string csv = "0, GPU-aaa, NVIDIA GeForce RTX 4090\r\n1, GPU-bbb, NVIDIA GeForce RTX 3080\r\n\r\n";
		List<LaunchWebUIBatFile.CudaGpuInfo> list = LaunchWebUIBatFile.ParseNvidiaSmiGpuCsv(csv);
		Assert.That(list.Count, Is.EqualTo(2));
		Assert.That(list[0].Index, Is.EqualTo(0));
		Assert.That(list[0].Uuid, Is.EqualTo("GPU-aaa"));
		Assert.That(list[0].Name, Is.EqualTo("NVIDIA GeForce RTX 4090"));
		Assert.That(list[1].Index, Is.EqualTo(1));
		Assert.That(list[1].Label, Is.EqualTo("1: NVIDIA GeForce RTX 3080"));
	}

	[Test]
	public void ParseNvidiaSmi_KeepsCommasInsideTheCardName() {
		string csv = "0, GPU-aaa, NVIDIA A100, SXM4\n";
		List<LaunchWebUIBatFile.CudaGpuInfo> list = LaunchWebUIBatFile.ParseNvidiaSmiGpuCsv(csv);
		Assert.That(list.Count, Is.EqualTo(1));
		Assert.That(list[0].Name, Is.EqualTo("NVIDIA A100, SXM4"));
	}

	[Test]
	public void Resolve_PrefersUuid_AndClampKeepsOnlyReportedIndices() {
		var devices = new List<LaunchWebUIBatFile.CudaGpuInfo> {
			new LaunchWebUIBatFile.CudaGpuInfo(0, "GPU-aaa", "First"),
			new LaunchWebUIBatFile.CudaGpuInfo(1, "GPU-bbb", "Second"),
		};
		Assert.That(LaunchWebUIBatFile.ResolveCudaVisibleDevicesToken(1, devices), Is.EqualTo("GPU-bbb"));
		Assert.That(LaunchWebUIBatFile.ResolveCudaVisibleDevicesToken(-1, devices), Is.EqualTo(""));
		Assert.That(LaunchWebUIBatFile.ClampSdGpuSelection(-1, devices), Is.EqualTo(-1));
		Assert.That(LaunchWebUIBatFile.ClampSdGpuSelection(1, devices), Is.EqualTo(1));
		Assert.That(LaunchWebUIBatFile.ClampSdGpuSelection(9, devices), Is.EqualTo(1));
		var noUuid = new List<LaunchWebUIBatFile.CudaGpuInfo> {
			new LaunchWebUIBatFile.CudaGpuInfo(0, "", "Only"),
		};
		Assert.That(LaunchWebUIBatFile.ResolveCudaVisibleDevicesToken(0, noUuid), Is.EqualTo("0"));
	}
}
