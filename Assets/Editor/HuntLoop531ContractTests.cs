using System.IO;
using NUnit.Framework;

public sealed class HuntLoop531ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop531_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EquipMaterial_on_ALL( _screenSpaceAO_bake_matCopy );"));
	}
}
