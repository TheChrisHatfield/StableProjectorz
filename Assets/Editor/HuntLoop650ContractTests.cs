using System.IO;
using NUnit.Framework;

/// <summary>One null upscaler aborted the upscaler list before None was inserted.</summary>
public sealed class HuntLoop650ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UpscalerList_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(src, Does.Contain("if (upscaler == null) continue;"));
		Assert.That(src, Does.Contain("name != null && name.ToLower()"));
	}
}
