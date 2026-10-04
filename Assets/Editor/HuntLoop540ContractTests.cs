using System.IO;
using NUnit.Framework;

public sealed class HuntLoop540ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop540_NullSafeCall() {
		string src = Read("Assets", "_gm", "Layouts", "Skeleton", "Global_Skeleton_UI.cs");
		Assert.That(src, Does.Contain("MainViewport_UI.instance?.ReapplyInnerRibbonLayoutFromSettings();"));
	}
}
