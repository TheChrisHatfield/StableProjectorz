using System.IO;
using NUnit.Framework;

public sealed class HuntLoop201ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AoBakeProgress_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ReportProgress(progress01)"));
	}
}
