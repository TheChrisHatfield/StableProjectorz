using System.IO;
using NUnit.Framework;

public sealed class HuntLoop364ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop364_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StartCoroutine(ConfirmGenerateStarted_crtn(hub, backgrounds, ok, fail));"));
	}
}
