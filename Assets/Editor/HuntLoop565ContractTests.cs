using System.IO;
using NUnit.Framework;

/// <summary>Noise fill allocated a texture when the serialized size was zero.</summary>
public sealed class HuntLoop565ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Noise_SkipsNonPositiveSize() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "NoiseFill", "Make_Uniform_Noise_RGB.cs");
		Assert.That(src, Does.Contain("if (textureSize < 1) return;"));
	}
}
