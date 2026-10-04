using System.IO;
using NUnit.Framework;

public sealed class HuntLoop480ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop480_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilationArg);"));
	}
}
