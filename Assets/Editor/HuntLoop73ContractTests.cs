using System.IO;
using NUnit.Framework;

/// <summary>
/// Brush ribbon clicks and the eyedropper frame loop threw when the viewport, status line, or a button was missing.
/// </summary>
public sealed class HuntLoop73ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BrushRibbon_SkipsMissingViewportStatusAndButtons() {
		string colors = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_Colors.cs");
		Assert.That(colors, Does.Contain("MainViewport_UI.instance == null || MainViewport_UI.instance.isCursorHoveringMe() == false"));

		string del = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_DeleteButton.cs");
		Assert.That(del, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Press Ctrl+E"));
		Assert.That(del, Does.Contain("if (_button == null || _button.gameObject.activeSelf == false)"));

		string fill = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_BucketFill.cs");
		Assert.That(fill, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Press Ctrl+F"));
		Assert.That(fill, Does.Contain("if (_button != null)"));

		string size = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_Size.cs");
		Assert.That(size, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Shift + RightMouseDrag"));
		Assert.That(size, Does.Contain("if (_brushSize_text != null)"));

		string eye = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_EyeDropperTool.cs");
		Assert.That(eye, Does.Contain("MainViewport_UI.instance == null"));
		Assert.That(eye, Does.Contain("if (Coroutines_MGR.instance != null)"));
		Assert.That(eye, Does.Contain("if (_textureFetchHelper == null) return"));

		string pressure = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_PressureMode.cs");
		Assert.That(pressure, Does.Contain("if (Settings_MGR.instance != null)"));
	}
}
