using System.IO;
using NUnit.Framework;

/// <summary>A missing seed field or randomize button threw on Start and blocked the seed row.</summary>
public sealed class HuntLoop657ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SeedInput_SkipsMissingFieldAndButton() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Seed_Input_UI.cs");
		Assert.That(src, Does.Contain("if (_randomize_button == null) return;"));
		Assert.That(src, Does.Contain("if (_intInput == null) return;"));
		Assert.That(src, Does.Contain("_intInput != null ? _intInput.recentVal : -1"));
	}
}
