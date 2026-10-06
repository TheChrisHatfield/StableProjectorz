using System.IO;
using NUnit.Framework;

/// <summary>ControlNet image copies allocated a texture from a zero-size source.</summary>
public sealed class HuntLoop563ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetCopies_RejectZeroSize() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs");
		Assert.That(src, Does.Contain("if (src.width < 1 || src.height < 1) return null;"));
		Assert.That(src, Does.Contain("if (src == null || src.width < 1 || src.height < 1) return null;"));
	}
}
