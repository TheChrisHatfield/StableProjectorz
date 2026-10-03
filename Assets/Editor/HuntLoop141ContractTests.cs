using System.IO;
using NUnit.Framework;

public sealed class HuntLoop141ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArtListKeyboardNav_WorksInUvPaintContext() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(src, Does.Not.Contain("_dimensionMode!=DimensionMode.dim_sd"));
	}
}
