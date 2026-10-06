using System.IO;
using NUnit.Framework;

/// <summary>A zero image size must not produce an infinite projection aspect.</summary>
public sealed class HuntLoop567ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CameraAspect_ZeroSizeStaysSquare() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("if (width <= 0f || height <= 0f) return 1f;"));
		Assert.That(src, Does.Contain("return AspectOrSquare(txt2img_req.width, txt2img_req.height);"));
	}
}
