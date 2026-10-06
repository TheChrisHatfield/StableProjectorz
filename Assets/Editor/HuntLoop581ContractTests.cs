using System.IO;
using NUnit.Framework;

/// <summary>Normals camera set aspect from a missing target.</summary>
public sealed class HuntLoop581ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void NormalsCamera_SkipsEmptyAspect() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Normals", "Normals_UserCamera.cs");
		Assert.That(src, Does.Contain("tex == null || tex.width < 1 || tex.height < 1"));
		Assert.That(src, Does.Contain("rt.height < 1 || _camera == null"));
	}
}
