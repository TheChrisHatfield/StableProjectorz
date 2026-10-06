using System.IO;
using NUnit.Framework;

/// <summary>A null POV slot must not crash projection visibility or alignment.</summary>
public sealed class HuntLoop569ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectionInit_SkipsNullPovAndMissingMask() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs");
		Assert.That(src, Does.Contain("if (povSlot == null || !povSlot.wasEnabled) continue;"));
		Assert.That(src, Does.Contain("if (visibilRT == null || visibilRT.texArray == null) continue;"));
		Assert.That(src, Does.Contain("genData != null && genData._byproductsOfRequest != null"));
	}
}
