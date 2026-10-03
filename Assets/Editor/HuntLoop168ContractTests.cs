using System.IO;
using NUnit.Framework;

public sealed class HuntLoop168ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Img2Img_GuardsArchiveWillGenerate() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("public static GenData2D make_img2img"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}
}
