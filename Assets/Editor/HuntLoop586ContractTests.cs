using System.IO;
using NUnit.Framework;

/// <summary>Img2img texture size divided by a zero hi-res scale.</summary>
public sealed class HuntLoop586ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Img2ImgSize_UsesUnitScaleWhenHrScaleIsNotPositive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("im.hr_scale_spz > 0f ? im.hr_scale_spz : 1f"));
	}
}
