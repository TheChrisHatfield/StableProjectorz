using System.IO;
using NUnit.Framework;

public sealed class HuntLoop408ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop408_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("Images_ImportHelper.instance?.ImportCustomImageButton( genData.kind, allow_multipleFiles, OnImportCustomImage_OK);"));
	}
}
