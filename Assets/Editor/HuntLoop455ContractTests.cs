using System.IO;
using NUnit.Framework;

public sealed class HuntLoop455ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop455_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_Original.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilArg);"));
	}
}
