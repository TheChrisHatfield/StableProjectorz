using System.IO;
using NUnit.Framework;

public sealed class HuntLoop236ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AddonsBatMissing_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Launch_Addons_Bat_File.cs");
		Assert.That(src, Does.Contain("not found. Use it to start the game"));
	}
}
