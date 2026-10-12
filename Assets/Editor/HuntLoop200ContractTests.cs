using System.IO;
using NUnit.Framework;

public sealed class HuntLoop200ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UdimScan_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "UDIMs", "UDIMs_Helper.cs");
		Assert.That(src, Does.Contain("Importing, scanning UVs"));
		Assert.That(src, Does.Contain("Could not read UVs"));
		Assert.That(src, Does.Contain("SynchronizationContext.Current == null"));
		Assert.That(src, Does.Contain("FinishWithAtLeastOneUdim"));
	}
}
