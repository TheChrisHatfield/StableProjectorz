using System.IO;
using NUnit.Framework;

public sealed class HuntLoop183ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AoPreview_NullSafeRenderer() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ShowFinalMat_on_ALL"));
	}
}
