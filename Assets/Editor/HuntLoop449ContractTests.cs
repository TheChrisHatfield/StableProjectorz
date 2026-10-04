using System.IO;
using NUnit.Framework;

public sealed class HuntLoop449ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop449_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_EmptyNothing.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilateArg);"));
	}
}
