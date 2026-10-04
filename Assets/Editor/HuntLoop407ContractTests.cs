using System.IO;
using NUnit.Framework;

public sealed class HuntLoop407ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop407_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("Save_MGR.instance?.Save2DArt( texturesDict, destroyTexs:destroyWhenDone );"));
	}
}
