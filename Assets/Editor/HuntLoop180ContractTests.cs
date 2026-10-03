using System.IO;
using NUnit.Framework;

public sealed class HuntLoop180ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DumpArtImages_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("Dump all Art images into a folder"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}
}
