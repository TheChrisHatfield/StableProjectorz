using System.IO;
using NUnit.Framework;

/// <summary>The quick-links divider uses a wide hit target and a horizontal resize cursor.</summary>
public sealed class FileBrowserQuickLinksResizeCursorTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Divider_UsesResizeCursorAndImmediateDrag() {
		string handle = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowserQuickLinksResizer.cs");
		Assert.That(handle, Does.Contain("useDragThreshold = false"));
		Assert.That(handle, Does.Contain("Cursor.SetCursor"));
		Assert.That(handle, Does.Contain("OnPointerEnter"));
		Assert.That(handle, Does.Contain("IScrollHandler"));
		Assert.That(handle, Does.Contain("ScrollBesideDivider"));

		string browser = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowser.cs");
		Assert.That(browser, Does.Contain("new Vector2( 16f, separator.sizeDelta.y )"));
		Assert.That(browser, Does.Contain("new Vector2( -2f, 0f )"));
		Assert.That(browser, Does.Contain("target.OnScroll( eventData )"));
	}
}
