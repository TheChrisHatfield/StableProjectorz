using System.IO;
using NUnit.Framework;

/// <summary>
/// Connection-panel hover built a pointer event before an EventSystem existed.
/// </summary>
public sealed class HuntLoop94ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ConnectionHover_SkipsMissingEventSystem() {
		string src = Read("Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs");
		Assert.That(src, Does.Contain("if (_raycaster == null || EventSystem.current == null){ return false; }"));
	}
}
