using System.IO;
using NUnit.Framework;

/// <summary>A missing UDIM file threw while building the texture array and shifted later tiles.</summary>
public sealed class HuntLoop643ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UdimLoad_KeepsMissingSlices() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "UDIMs", "RenderUdims.cs");
		Assert.That(src, Does.Contain("addHere.Add(null)"));
		Assert.That(src, Does.Contain("if (texArr != null)"));
	}
}
