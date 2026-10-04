using System.IO;
using NUnit.Framework;

public sealed class HuntLoop412ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop412_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.Restore_CamerasPlacements(icon._genData);"));
	}
}
