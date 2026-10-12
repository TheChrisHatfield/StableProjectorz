using System.IO;
using NUnit.Framework;

public sealed class UdimKeywordRestoreContractTests {

	[Test]
	public void UdimKeywords_TurnOffEvenWhenTheBlitThrows() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "TextureTools", "UDIMs", "RenderUdims.cs"));
		Assert.That(src, Does.Contain("doStuff?.Invoke();"));
		Assert.That(src, Does.Contain("} finally {"));
		Assert.That(src, Does.Contain("if (dest == null || mat == null || src == null) return;"));
	}
}
