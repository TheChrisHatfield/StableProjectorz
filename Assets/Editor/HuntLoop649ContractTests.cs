using System.IO;
using NUnit.Framework;

/// <summary>One null sampler aborted the dropdown and selection restore.</summary>
public sealed class HuntLoop649ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SamplerList_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Samplers.cs");
		Assert.That(src, Does.Contain("if (sampler == null) continue;"));
		Assert.That(src, Does.Contain("newOptions.FindIndex(opt => opt.text == previousSelection)"));
		Assert.That(src, Does.Not.Contain("Array.FindIndex(_listOfSamplers.samplers"));
	}
}
