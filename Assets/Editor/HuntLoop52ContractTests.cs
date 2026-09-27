using System.IO;
using NUnit.Framework;

public sealed class HuntLoop52ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void EditModeListeners_UnsubscribeOnDestroy() {
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"),
			Does.Contain("MultiView_Ribbon_UI.OnStartEditMode -= OnStartEditMode"));
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"),
			Does.Contain("MultiView_Ribbon_UI.OnStop1_EditMode -= OnStopEditMode"));
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_CamsSlider_Darkner_UI.cs"),
			Does.Contain("MultiView_Ribbon_UI.OnStop1_EditMode -= OnStopEditMode"));
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_SortButtons_UI.cs"),
			Does.Contain("MultiView_Ribbon_UI.OnStartEditMode -= OnStartEditMode"));
	}

	[Test]
	public void OrbitAutoBlend_RequiresEnabledBool() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		int i = src.IndexOf("case \"spz.cmd.set_orbit_auto_blend\":", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(700, src.Length - i));
		Assert.That(body, Does.Contain("enabled bool required"));
		Assert.That(body, Does.Not.Contain("?? true"));
	}

	[Test]
	public void StartupReads_SkipMissingSettingsAndCursor() {
		Assert.That(Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "Gen3D_BrushRibbon_UI_Direction.cs"),
			Does.Contain("if (Cursor_UI.instance != null)"));
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs"),
			Does.Contain("if (Settings_MGR.instance != null)"));
		Assert.That(Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs"),
			Does.Contain("if (_editPOV_toggles != null && _editPOV_toggles.Count > 0)"));
		Assert.That(Read("Assets", "_gm", "Features", "3D Generate", "Generation3D_Prompt_UI.cs"),
			Does.Contain("if (Settings_MGR.instance != null)"));
	}
}
