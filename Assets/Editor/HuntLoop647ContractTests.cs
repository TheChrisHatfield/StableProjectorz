using System.IO;
using NUnit.Framework;

/// <summary>One null VAE entry aborted the whole VAE dropdown.</summary>
public sealed class HuntLoop647ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeList_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("if (model == null) continue;"));
	}
}
