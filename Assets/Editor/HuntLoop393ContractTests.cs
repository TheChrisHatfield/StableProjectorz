using System.IO;
using NUnit.Framework;

public sealed class HuntLoop393ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop393_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.DoForIsolatedMeshes(_myMeshes, doSomething:Render_the_Visibilities);"));
	}
}
