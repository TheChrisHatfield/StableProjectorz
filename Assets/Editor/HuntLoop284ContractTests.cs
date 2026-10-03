using System.IO;
using NUnit.Framework;

public sealed class HuntLoop284ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt284_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ReportProgress(val);"));
	}
}
