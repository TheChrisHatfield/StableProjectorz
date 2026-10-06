using System.IO;
using NUnit.Framework;

/// <summary>Screenshot readback built a copy from a missing or zero-size texture.</summary>
public sealed class HuntLoop560ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Screenshot_DropsEmptyReadback() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Screenshot", "Screenshot_MGR.cs");
		Assert.That(src, Does.Contain("if (tex2D == null || tex2D.width < 1 || tex2D.height < 1)"));
	}
}
