using System.IO;
using NUnit.Framework;

public sealed class HuntLoop450ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop450_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_EmptyNothing.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(erodeArg);"));
	}
}
