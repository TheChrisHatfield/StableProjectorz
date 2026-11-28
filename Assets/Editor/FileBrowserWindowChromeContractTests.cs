using System.IO;
using NUnit.Framework;

/// <summary>The file browser title bar has minimize, maximize, and close.</summary>
public sealed class FileBrowserWindowChromeContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TitleBar_HasCaptionButtons() {
		string chrome = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowserWindowChrome.cs");
		Assert.That(chrome, Does.Contain("CaptionMinimize"));
		Assert.That(chrome, Does.Contain("CaptionMaximize"));
		Assert.That(chrome, Does.Contain("CaptionClose"));
		Assert.That(chrome, Does.Contain("colors.normalColor = bar"));
		Assert.That(chrome, Does.Contain("ApplyBarColor"));
		Assert.That(chrome, Does.Contain("keep.parent != window"));
		Assert.That(chrome, Does.Contain("windowImage.enabled = false"));
		Assert.That(chrome, Does.Contain("TitleStripHeight"));
		Assert.That(chrome, Does.Contain("CloseFromCaption"));

		string browser = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowser.cs");
		Assert.That(browser, Does.Contain("EnsureWindowChrome"));
		Assert.That(browser, Does.Contain("WindowIsMinimized"));
	}
}
