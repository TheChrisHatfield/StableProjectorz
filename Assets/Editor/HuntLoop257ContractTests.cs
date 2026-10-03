using System.IO;
using NUnit.Framework;

public sealed class HuntLoop257ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt257_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ShowStatusText(toolName + "" triggered."", false, 1.2f, false);"));
	}
}
