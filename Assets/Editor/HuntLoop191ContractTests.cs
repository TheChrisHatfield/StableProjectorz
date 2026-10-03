using System.IO;
using NUnit.Framework;

public sealed class HuntLoop191ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RemBg_NoIcon_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 5, false)"));
	}
}
