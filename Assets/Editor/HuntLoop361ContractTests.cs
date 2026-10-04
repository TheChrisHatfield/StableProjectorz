using System.IO;
using NUnit.Framework;

public sealed class HuntLoop361ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop361_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(src, Does.Contain("WorkflowRibbon_UI.instance?.Set_CurrentMode(mode, false);"));
	}
}
