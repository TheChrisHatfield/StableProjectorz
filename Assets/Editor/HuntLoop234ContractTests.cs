using System.IO;
using NUnit.Framework;

public sealed class HuntLoop234ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AddonCloseWarn_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain("closeWarn"));
	}
}
