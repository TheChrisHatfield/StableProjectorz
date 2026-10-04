using System.IO;
using NUnit.Framework;

public sealed class HuntLoop529ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop529_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Klein", "SD_KleinStructureChannel.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();"));
	}
}
