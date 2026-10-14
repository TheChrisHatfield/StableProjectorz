using System.IO;
using NUnit.Framework;

public sealed class HuntLoop534ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop534_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilationArg);"));
		Assert.That(src, Does.Contain("_numAO_renderIterations * 0.2f"));
		Assert.That(src, Does.Contain("_numAO_renderIterations * 0.8f"));
		Assert.That(src, Does.Not.Contain("_numAO_renderIterations/0.2"));
		Assert.That(src, Does.Not.Contain("_numAO_renderIterations/0.8"));
		Assert.That(src, Does.Contain("_helper_uvTex?.Dispose()"));
		Assert.That(src, Does.Contain("_preview_AO_texture1?.Dispose()"));
		Assert.That(src, Does.Contain("_preview_AO_texture2?.Dispose()"));
		int cleanup = src.IndexOf("void CompleteBake_and_Cleanup()", System.StringComparison.Ordinal);
		Assert.That(cleanup, Is.GreaterThan(0));
		string body = src.Substring(cleanup, System.Math.Min(1600, src.Length - cleanup));
		Assert.That(body, Does.Contain("finally"));
		Assert.That(body.IndexOf("ShowFinalMat_on_ALL", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("finally", System.StringComparison.Ordinal)));
	}
}
