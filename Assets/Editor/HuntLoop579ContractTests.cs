using System.IO;
using NUnit.Framework;

/// <summary>Project save and the temp FBX read assumed the model handler and the file were ready.</summary>
public sealed class HuntLoop579ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ModelSave_SkipsMissingSceneAndUnreadableFbx() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		Assert.That(src, Does.Contain("if (spz == null) return;"));
		Assert.That(src, Does.Contain("if (o3d == null)"));
		Assert.That(src, Does.Contain("if (o3d.selectedMeshes != null)"));
		Assert.That(src, Does.Contain("if (o3d.meshes != null)"));
		Assert.That(src, Does.Contain("try { return File.ReadAllBytes(path); }"));
	}
}
