using System.IO;
using NUnit.Framework;

public sealed class HuntLoop252ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt252_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs");
		Assert.That(src, Does.Contain(@"	        Viewport_StatusText.instance?.ShowStatusText(text, false, dur, false);"));
	}
}
