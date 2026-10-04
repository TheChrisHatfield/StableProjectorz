using System.IO;
using NUnit.Framework;

public sealed class HuntLoop368ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop368_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EquipMaterial_on_Specific(ModelsHandler_3D.instance.selectedMeshes, _normals_mat);"));
	}
}
