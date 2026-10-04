using System.IO;
using NUnit.Framework;

public sealed class HuntLoop471ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop471_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_Input.cs");
		Assert.That(src, Does.Contain("PaintUndo_MGR.instance?.TryRedo();"));
	}
}
