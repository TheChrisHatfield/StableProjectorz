using System.IO;
using NUnit.Framework;

public sealed class HuntLoop539ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop539_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "RightColumn_UI.cs");
		Assert.That(src, Does.Contain("Global_Skeleton_UI.instance?.Place_onto_RightColumn(transform as RectTransform);"));
	}
}
