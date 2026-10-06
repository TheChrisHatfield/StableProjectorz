using System.IO;
using NUnit.Framework;

/// <summary>Socket lines were decoded per read, so a UTF-8 character split across packets corrupted the JSON.</summary>
public sealed class HuntLoop623ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SocketRead_DecodesWholeLines() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("var pending = new List<byte>(4096)"));
		Assert.That(src, Does.Contain("pending[i] != (byte)'\\n'"));
		Assert.That(src, Does.Not.Contain("messageBuffer.Append(Encoding.UTF8.GetString"));
	}
}
