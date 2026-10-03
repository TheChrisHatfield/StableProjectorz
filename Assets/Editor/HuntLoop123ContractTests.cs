using System.IO;
using NUnit.Framework;

/// <summary>
/// Comparing a longer catalog against an empty dropdown indexed options[0] and killed the refresh.
/// </summary>
public sealed class HuntLoop123ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CatalogPopulate_SkipsCompareWhenCountsAlreadyDiffer() {
		foreach (string file in new[] { "SD_Neural_Models.cs", "SD_VAE.cs", "SD_Samplers.cs", "SD_Scheduler.cs" }) {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", file);
			Assert.That(src, Does.Contain("&& !different"), file);
			Assert.That(src, Does.Contain("prevIx < "), file);
		}
	}
}
