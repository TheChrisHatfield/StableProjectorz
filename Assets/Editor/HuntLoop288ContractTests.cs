using System.IO;
using NUnit.Framework;

public sealed class HuntLoop288ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt288_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "Viewport_StatusText.cs");
		Assert.That(src, Does.Contain(@"		        WelcomeScreenNovices_MGR.instance?.Show();"));
	}
}
