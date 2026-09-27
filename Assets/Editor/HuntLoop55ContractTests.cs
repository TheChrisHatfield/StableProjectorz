using System.IO;
using NUnit.Framework;

/// <summary>
/// Catalog polls started on Coroutines_MGR outlive the UI that owns them unless OnDestroy stops the loop.
/// </summary>
public sealed class HuntLoop55ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HostCatalogLoops_StopOnDestroy() {
		string cn = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(cn, Does.Contain("_hostFetchLoop = StartCtrlNetCrtn( FetchContiniously() )"));
		Assert.That(cn, Does.Contain("crtnMgr.StopCoroutine(_hostFetchLoop)"));
		Assert.That(cn, Does.Contain("while (this != null)"));
		Assert.That(cn, Does.Not.Contain("yield return StartCtrlNetCrtn( Fetch_WebuiInfo_crtn() )"));

		string[] catalogs = {
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Samplers.cs"),
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs"),
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs"),
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs"),
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs"),
		};
		foreach (string rel in catalogs) {
			string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), rel));
			Assert.That(src, Does.Contain("_catalogFetch = Coroutines_MGR.instance.StartCoroutine"), rel);
			Assert.That(src, Does.Contain("StopCoroutine(_catalogFetch)"), rel);
			Assert.That(src, Does.Contain("if (this == null) yield break"), rel);
		}

		string up = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(up, Does.Contain("if (StableDiffusion_Hub.instance == null) return"));
	}
}
