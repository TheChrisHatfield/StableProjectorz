using System.IO;
using NUnit.Framework;

/// <summary>Sidebar pins and recent folders collapse, share a folder icon, and can be unpinned from the menu.</summary>
public sealed class FileBrowserSidebarSectionsContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Sidebar_HasCollapsiblePinsAndRecentAndUnpin() {
		string browser = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowser.cs");
		Assert.That(browser, Does.Contain("CreateSidebarSection( \"Quick pins\""));
		Assert.That(browser, Does.Contain("CreateSidebarSection( \"Recent\""));
		Assert.That(browser, Does.Contain("CreateSidebarSection( \"This PC\""));
		Assert.That(browser, Does.Contain("allQuickLinks[i].Role == role"));
		Assert.That(browser, Does.Contain("SidebarRole.Pin"));
		Assert.That(browser, Does.Contain("SidebarRole.Recent"));
		Assert.That(browser, Does.Contain("m_skin.FolderIcon"));

		string menu = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowserContextMenu.cs");
		Assert.That(menu, Does.Contain("Remove from quick pin"));

		string section = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowserSidebarSection.cs");
		Assert.That(section, Does.Contain("localEulerAngles = Expanded ? new Vector3( 0f, 0f, -90f ) : Vector3.zero"));
		Assert.That(section, Does.Contain("if( !Collapsible )"));
	}
}
