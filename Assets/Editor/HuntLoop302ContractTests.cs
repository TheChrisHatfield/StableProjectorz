using System.IO;
using NUnit.Framework;

public sealed class HuntLoop302ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop302_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.ImportModel_via_Filepath( files[0],  keep_art_icons:_is_importAndKeepIcons);"));
	}
}
