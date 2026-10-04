using System.IO;
using NUnit.Framework;

public sealed class HuntLoop308ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop308_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonInstaller_MGR.cs");
		Assert.That(src, Does.Contain("Addon_MGR.instance?.UnloadAddon(addonId, () => unloadDone = true);"));
	}
}
