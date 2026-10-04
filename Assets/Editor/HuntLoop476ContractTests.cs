using System.IO;
using NUnit.Framework;

public sealed class HuntLoop476ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop476_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("ProjectorCameras_MGR.instance?.RenderProjCamera( projCam, guidsSorted_ix, _accumulation_uv_RT);"));
	}
}
