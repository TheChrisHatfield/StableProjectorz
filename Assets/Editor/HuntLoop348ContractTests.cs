using System.IO;
using NUnit.Framework;

public sealed class HuntLoop348ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop348_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(src, Does.Contain("Settings_MGR.instance?.set_sd_inpaintingMaskInvert_from_api(on);"));
	}
}
