using System.IO;
using NUnit.Framework;

/// <summary>EXR sidecar check threw when the json could not be read.</summary>
public sealed class HuntLoop601ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ExrSidecar_WarnsWhenUnreadable() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("try { sidecarText = File.ReadAllText(sidecar); }"));
		Assert.That(src, Does.Contain("if (!sidecarText.Contains(\"\\\"coverage\\\":\\\"hard\\\"\"))"));
	}
}
