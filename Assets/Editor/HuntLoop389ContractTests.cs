using System.IO;
using NUnit.Framework;

public sealed class HuntLoop389ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop389_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EquipMaterial_on_Specific(myMeshes, visMat);"));
	}
}
