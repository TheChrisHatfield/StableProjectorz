using System.IO;
using NUnit.Framework;

/// <summary>Mask-distance blur allocated a downsampled depth texture from an empty mask.</summary>
public sealed class HuntLoop572ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Downsample_SkipsEmptyMask() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Depth", "PreventBlur_if_DistanceFromMask.cs");
		Assert.That(src, Does.Contain("if (downWidth < 1 || downHeight < 1) return;"));
	}
}
