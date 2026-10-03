using System.IO;
using NUnit.Framework;

/// <summary>
/// Art-icon group shortcuts read the keyboard, viewport, and selected generation before they exist.
/// </summary>
public sealed class HuntLoop91ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArtGroupShortcuts_SkipMissingKeyboardViewportAndGeneration() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("if (Keyboard.current == null) return;"));
		Assert.That(src, Does.Contain("if (grp == null) return;"));
		Assert.That(src, Does.Contain("if (MainViewport_UI.instance == null) return;"));
		Assert.That(src, Does.Contain("if (gen_guids == null) return;"));
		Assert.That(src, Does.Contain("if (icon == null || icon._genData == null) return;"));
	}
}
