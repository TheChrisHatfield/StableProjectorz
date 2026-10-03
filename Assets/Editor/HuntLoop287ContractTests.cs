using System.IO;
using NUnit.Framework;

public sealed class HuntLoop287ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt287_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Intro Panels", "WelcomeScreenCMD UI", "WelcomeScreenCMD_MGR.cs");
		Assert.That(src, Does.Contain(@"	        WelcomeScreenNovices_MGR.instance?.Show(delay:0);"));
	}
}
