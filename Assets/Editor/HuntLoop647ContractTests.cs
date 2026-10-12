using System.IO;
using NUnit.Framework;

/// <summary>A UDIM set with no texture array threw the next time something asked for its size.</summary>
public sealed class HuntLoop647ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void EmptyUdim_DoesNotReadAMissingArray() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "UDIMs", "RenderUdims.cs");
		Assert.That(src, Does.Contain("texArray != null ? texArray.width : 0"));
		Assert.That(src, Does.Contain("texArray != null ? texArray.volumeDepth : 0"));
	}
}
