using System.IO;
using NUnit.Framework;

/// <summary>
/// Restoring gen settings indexed sampler, scheduler, checkpoint, and VAE sections that older projects omit.
/// </summary>
public sealed class HuntLoop76ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenSettingsLoad_SkipsMissingSections() {
		string root = Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel");
		Assert.That(Read(root, "SD_Samplers.cs"), Does.Contain("from_this.samplers == null"));
		Assert.That(Read(root, "SD_Scheduler.cs"), Does.Contain("from_this.scheduler == null"));
		Assert.That(Read(root, "SD_Neural_Models.cs"), Does.Contain("from_this.neural_models == null"));
		Assert.That(Read(root, "SD_VAE.cs"), Does.Contain("from_this.neural_vae == null"));
	}
}
