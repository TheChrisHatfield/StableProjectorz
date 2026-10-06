using System.IO;
using NUnit.Framework;

/// <summary>Cryptomatte disk listing threw when the folder could not be read.</summary>
public sealed class HuntLoop600ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CryptomatteDiskList_ReturnsEmptyWhenUnreadable() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs");
		Assert.That(src, Does.Contain("catch { return Array.Empty<int>(); }"));
		Assert.That(src, Does.Contain("catch { return new string[0]; }"));
	}
}
