using System.IO;
using NUnit.Framework;

/// <summary>ControlNet image load read a path that was missing or locked.</summary>
public sealed class HuntLoop577ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetImages_CatchUnreadableFiles() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		Assert.That(src, Does.Contain("!File.Exists(path)"));
		Assert.That(src, Does.Contain("try { fileData = File.ReadAllBytes(path); }"));
		Assert.That(src, Does.Contain("try { data = File.ReadAllBytes(path); }"));
	}
}
