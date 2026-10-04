using System.IO;
using NUnit.Framework;

public sealed class HuntLoop403ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop403_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Delight_MGR.instance?.ReduceShadows_ShadowR( _genData );"));
	}
}
