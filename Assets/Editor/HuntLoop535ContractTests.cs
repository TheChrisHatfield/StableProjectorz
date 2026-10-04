using System.IO;
using NUnit.Framework;

public sealed class HuntLoop535ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop535_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Delight", "ShadowR_PythonRunner.cs");
		Assert.That(src, Does.Contain("SD_Neural_Models.instance?.UnloadModelCheckpoint();"));
	}
}
