using System.IO;
using NUnit.Framework;

public sealed class HuntLoop478ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop478_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("Inpaint_MaskPainter.instance?.ApplyColorLayer_To_UV_Textures( _accumulation_uv_RT, forStableDiffusionCapture: true );"));
	}
}
