using System.IO;
using NUnit.Framework;

/// <summary>
/// Model and VAE refresh yield the catalog parse. A bad body used to throw and stop that loop.
/// </summary>
public sealed class HuntLoop118ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CatalogParse_ReturnsNullInsteadOfThrowing() {
		foreach (string file in new[] {
			"SD_Neural_Models.cs", "SD_VAE.cs", "SD_Samplers.cs", "SD_Scheduler.cs", "SD_Upscalers.cs" }) {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", file);
			Assert.That(src, Does.Contain("if (string.IsNullOrWhiteSpace(jsonString)) return null;"), file);
			Assert.That(src, Does.Contain("catch {"), file);
			Assert.That(src, Does.Contain("return null;"), file);
		}
	}
}
