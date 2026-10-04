using System.IO;
using NUnit.Framework;

public sealed class HuntLoop475ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop475_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("ProjectorCameras_MGR.instance?.HighlightProjCamera_maybe(_accumulation_uv_RT);"));
	}
}
