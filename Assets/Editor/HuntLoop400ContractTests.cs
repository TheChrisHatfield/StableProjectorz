using System.IO;
using NUnit.Framework;

public sealed class HuntLoop400ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop400_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("SD_Upscalers.instance?.PlayAttentionAnim();"));
	}
}
