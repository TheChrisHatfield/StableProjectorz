using System.IO;
using NUnit.Framework;

public sealed class HuntLoop479ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop479_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("AmbientOcclusion_Baker.instance?.Blend_AO_into_some_RT( fromIcon, _accumulation_uv_RT );"));
	}
}
