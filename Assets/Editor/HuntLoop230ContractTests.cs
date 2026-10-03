using System.IO;
using NUnit.Framework;

public sealed class HuntLoop230ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ExportPartialReady_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain("Export: mesh written, textures were not — not marking it ready."));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText("));
	}
}
