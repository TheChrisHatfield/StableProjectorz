using System.IO;
using NUnit.Framework;

/// <summary>
/// Mesh select-all is documented as Ctrl+A / Ctrl+D. Bare A also drives the 3D alpha toggle.
/// </summary>
public sealed class HuntLoop59ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MeshSelectAll_RequiresCtrl_AndAlphaToggle_NullSafe() {
		string click = Read("Assets", "_gm", "Features", "3D Clicking", "ClickSelect_Meshes_MGR.cs");
		int start = click.IndexOf("void Click_maybe()");
		int end = click.IndexOf("ushort SampleMeshId");
		Assert.That(start, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(start));
		string body = click.Substring(start, end - start);
		Assert.That(body, Does.Contain("isKey_CtrlOrCommand_pressed()"));
		Assert.That(body, Does.Contain("SD_3D_Mesh.SelectAll()"));
		Assert.That(body, Does.Contain("SD_3D_Mesh.DeselectAll()"));
		Assert.That(body, Does.Not.Contain("for(int i=0; i<meshes.Count; ++i)"));
		Assert.That(body, Does.Contain("ModelsHandler_3D.instance != null"));

		string gen3d = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		int shortcuts = gen3d.IndexOf("void Shortcuts_maybe()");
		int refresh = gen3d.IndexOf("void Refresh_SliderTexts()", shortcuts);
		Assert.That(shortcuts, Is.GreaterThan(0));
		string shortBody = gen3d.Substring(shortcuts, refresh - shortcuts);
		Assert.That(shortBody, Does.Contain("_showAlphaOnly_toggle != null"));
	}
}
