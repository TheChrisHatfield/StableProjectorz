using System.IO;
using NUnit.Framework;

public sealed class HuntLoop250ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt250_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Launch_Addons_Bat_File.cs");
		Assert.That(src, Does.Contain(@"			} else if (Viewport_StatusText.instance != null && launched) {
				Viewport_StatusText.instance?.ShowStatusText(
					$""Launched {DefaultBatName}. Stop Play Mode; use the bat for the player build."", false, 6f, false);"));
	}
}
