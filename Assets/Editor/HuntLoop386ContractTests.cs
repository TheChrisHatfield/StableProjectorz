using System.IO;
using NUnit.Framework;

public sealed class HuntLoop386ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop386_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_POVdefaults_UI.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.Set_ProjMatrixCenter_ofCamera( 0, Vector2.one * 0.5f );"));
	}
}
