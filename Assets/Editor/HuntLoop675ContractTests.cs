using System.IO;
using NUnit.Framework;

/// <summary>The leftover generate wrapper threw on Start when its button was unbound.</summary>
public sealed class HuntLoop675ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SdGeneration_SkipsMissingButton() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "SD_Generation.cs");
		Assert.That(src, Does.Contain("if (_generate_button == null) return;"));
	}
}
