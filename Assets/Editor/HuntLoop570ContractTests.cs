using System.IO;
using NUnit.Framework;

/// <summary>A null POV entry must not be written into the projection matrix list.</summary>
public sealed class HuntLoop570ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PovMatrix_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Logic", "CameraTools.cs");
		Assert.That(src, Does.Contain("if (fromThisPOVs == null) return;"));
		Assert.That(src, Does.Contain("if(pov == null || pov.wasEnabled==false){ continue; }"));
	}
}
