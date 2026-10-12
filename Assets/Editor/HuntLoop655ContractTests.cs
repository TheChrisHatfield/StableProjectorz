using System.IO;
using NUnit.Framework;

/// <summary>An upscaler with a null or empty name still entered the list as a blank row.</summary>
public sealed class HuntLoop655ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UpscalerList_SkipsEmptyName() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(upscaler.name)) continue;"));
		Assert.That(src, Does.Not.Contain("newNames.Add(upscaler.name ?? \"\")"));
	}
}
