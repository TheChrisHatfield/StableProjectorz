using System.IO;
using NUnit.Framework;

/// <summary>Array render used the first target before checking the list.</summary>
public sealed class HuntLoop597ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TextureArrayRender_SkipsMissingTargets() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Logic", "CameraTools.cs");
		Assert.That(src, Does.Contain("targetTextureArrays == null || targetTextureArrays.Count == 0"));
		Assert.That(src, Does.Contain("if (targetTextureArrays[ti] == null) return;"));
	}
}
