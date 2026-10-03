using System.IO;
using NUnit.Framework;

public sealed class HuntLoop289ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt289_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "Viewport_StatusText.cs");
		Assert.That(src, Does.Contain(@"		        CheckForUpdates_MGR.instance?.ShowPanel( recheckForUpdates:true );"));
	}
}
