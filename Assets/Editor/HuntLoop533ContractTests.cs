using System.IO;
using NUnit.Framework;

public sealed class HuntLoop533ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop533_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ShowFinalMat_on_ALL(finalTextureColor: _ao_accumulation_uvTex);"));
	}
}
