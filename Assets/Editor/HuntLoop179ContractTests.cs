using System.IO;
using NUnit.Framework;

public sealed class HuntLoop179ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MovedToPaintLayer_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Image moved to paint layer"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}
}
