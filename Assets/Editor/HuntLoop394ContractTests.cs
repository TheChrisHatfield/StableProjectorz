using System.IO;
using NUnit.Framework;

public sealed class HuntLoop394ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop394_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "View", "ViewCamera_FOV.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StopCoroutine(_restoreFovCrtn);"));
	}
}
