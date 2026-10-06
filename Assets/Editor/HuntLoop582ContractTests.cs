using System.IO;
using NUnit.Framework;

/// <summary>Content camera rendered into a missing or empty target list.</summary>
public sealed class HuntLoop582ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ContentCamera_SkipsMissingTargets() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Content", "Content_UserCamera.cs");
		Assert.That(src, Does.Contain("if (renderIntoHere == null) return;"));
		Assert.That(src, Does.Contain("renderIntoHere.Length == 0"));
		Assert.That(src, Does.Contain("if (renderIntoHere[i] == null) return;"));
		Assert.That(src, Does.Contain("rt.height < 1 || _camera == null"));
	}
}
