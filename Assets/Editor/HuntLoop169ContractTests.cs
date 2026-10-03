using System.IO;
using NUnit.Framework;

public sealed class HuntLoop169ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DimensionModeStatus_NullSafe() {
		string src = Read("Assets", "_gm", "Layouts", "Viewport (MainView)", "DimensionMode_MGR.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 3, false)"));
	}
}
