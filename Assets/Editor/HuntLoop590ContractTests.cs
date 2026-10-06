using System.IO;
using NUnit.Framework;

/// <summary>Assimp assigned a failed decode and threw on a missing external map.</summary>
public sealed class HuntLoop590ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AssimpTextures_SkipEmptyPathAndFailedDecode() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "AssimpLoader.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(path))"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(relativePath)) return null;"));
		Assert.That(src, Does.Contain("if (!t.LoadImage(bytes))"));
	}
}
