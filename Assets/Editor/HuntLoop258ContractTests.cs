using System.IO;
using NUnit.Framework;

public sealed class HuntLoop258ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt258_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_ValueAssistPanel_UI.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ShowStatusText(msg, false, 1.4f, false);"));
	}
}
