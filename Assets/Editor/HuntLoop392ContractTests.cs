using System.IO;
using NUnit.Framework;

public sealed class HuntLoop392ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop392_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dArg);"));
		int seam = src.IndexOf("void Alignments_AntiSeam(", System.StringComparison.Ordinal);
		Assert.That(seam, Is.GreaterThan(0));
		string body = src.Substring(seam, System.Math.Min(1800, src.Length - seam));
		int dilate = body.IndexOf("TextureDilation_MGR.instance?.Dillate(dArg);", System.StringComparison.Ordinal);
		int fin = body.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(dilate, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(dilate));
		Assert.That(body.Substring(fin), Does.Contain("Dispose_RT(ref dArg.separate_UVchunks_R8_WillAlter, true)"));
	}
}
