using System.IO;
using NUnit.Framework;

public sealed class HuntLoop424ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop424_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "MaskPainter.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilArg);"));
	}
}
