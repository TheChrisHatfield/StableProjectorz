using System.IO;
using NUnit.Framework;

/// <summary>
/// Mesh import, select-all, and delete threw when the confirm popup, handler, or a mesh was missing.
/// </summary>
public sealed class HuntLoop70ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MeshPanel_SkipsMissingPopupHandlerAndMesh() {
		string ui = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(ui, Does.Contain("if (string.IsNullOrEmpty(file)) return"));
		Assert.That(ui, Does.Contain("ConfirmPopup_UI.instance == null || ModelsHandler_3D.instance == null"));
		Assert.That(ui, Does.Contain("string.IsNullOrEmpty(files[0])"));
		Assert.That(ui, Does.Contain("if (meshes == null) return"));
		Assert.That(ui, Does.Contain("if (mesh == null) continue"));
		Assert.That(ui, Does.Contain("icon == null || icon.myMesh == null"));
		Assert.That(ui, Does.Not.Contain("meshes.ForEach"));

		string icon = Read("Assets", "_gm", "Features", "3D Models", "UI", "SD_subMesh_IconUI.cs");
		Assert.That(icon, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
		Assert.That(icon, Does.Contain("if (myMesh == null) return"));
	}
}
