using System.IO;
using NUnit.Framework;

/// <summary>The single-frame texture-array readback cleared the render target that was active before it.</summary>
public sealed class HuntLoop619ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SliceReadback_RestoresPreviousTarget() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("RenderTexture prevSliceActive = RenderTexture.active;"));
		Assert.That(src, Does.Contain("RenderTexture.active = prevSliceActive;"));
	}
}
