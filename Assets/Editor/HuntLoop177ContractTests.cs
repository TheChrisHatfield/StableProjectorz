using System.IO;
using NUnit.Framework;

public sealed class HuntLoop177ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportHelperFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Images_ImportHelper.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false)"));
	}
}
