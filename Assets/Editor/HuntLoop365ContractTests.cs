using System.IO;
using NUnit.Framework;

public sealed class HuntLoop365ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop365_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.DoForIsolatedMeshes(showThese, render);"));
	}
}
