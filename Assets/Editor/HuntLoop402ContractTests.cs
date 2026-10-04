using System.IO;
using NUnit.Framework;

public sealed class HuntLoop402ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop402_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("ImagePreview_in_Viewport_MGR.instance?.ShowImage( tex );"));
	}
}
