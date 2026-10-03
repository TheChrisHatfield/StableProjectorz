using System.IO;
using NUnit.Framework;

public sealed class HuntLoop157ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportOkUdimHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, textIsETA_number:false, 12, false)"));
	}
}
