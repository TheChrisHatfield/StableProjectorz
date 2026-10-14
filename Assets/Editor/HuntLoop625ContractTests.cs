using System.IO;
using NUnit.Framework;

/// <summary>Saving a texture as .jpeg was rejected even though .jpg encodes the same way.</summary>
public sealed class HuntLoop625ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TextureSave_AcceptsJpegExtension() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("exten == \".jpg\" || exten == \".jpeg\""));
		Assert.That(src, Does.Contain("exten != \".png\" && exten != \".jpg\" && exten != \".jpeg\" && exten != \".tga\""));
		Assert.That(src, Does.Contain("job.extension == \".jpg\" || job.extension == \".jpeg\""));
	}

	[Test]
	public void ClearRenderTexture_RestoresActiveTargetIfClearThrows() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		int i = src.IndexOf("public static void ClearRenderTexture(");
		Assert.That(i, Is.GreaterThan(0));
		int end = src.IndexOf("public static void Dispose_RT(", i);
		Assert.That(end, Is.GreaterThan(i));
		string body = src.Substring(i, end - i);
		int clear = body.IndexOf("GL.Clear(");
		int fin = body.IndexOf("finally");
		Assert.That(clear, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(clear));
		Assert.That(body, Does.Contain("RenderTexture.active = currentActiveRT"));
	}

	[Test]
	public void ChannelExpandAndArrayBlit_ReleaseTempsIfTheBlitThrows() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		int rgba = src.IndexOf("public static Texture2D R_to_RGBA_Texture2D(", System.StringComparison.Ordinal);
		int next = src.IndexOf("public enum TexArr_toTex2dList_arg", System.StringComparison.Ordinal);
		Assert.That(rgba, Is.GreaterThan(0));
		Assert.That(next, Is.GreaterThan(rgba));
		string rgbaBody = src.Substring(rgba, next - rgba);
		int blit = rgbaBody.IndexOf("Graphics.Blit(texR8, tempRT, mat)", System.StringComparison.Ordinal);
		int fin = rgbaBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(blit, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(blit));
		Assert.That(rgbaBody.Substring(fin), Does.Contain("ReleaseTemporary(tempRT)"));

		int blitFn = src.IndexOf("public static void Blit(Texture src, RenderTexture dest, Material mat=null)", System.StringComparison.Ordinal);
		Assert.That(blitFn, Is.GreaterThan(0));
		string blitBody = src.Substring(blitFn, System.Math.Min(1200, src.Length - blitFn));
		Assert.That(blitBody, Does.Contain("standIn = RenderTexture.GetTemporary(descriptor)"));
		int gpu = blitBody.IndexOf("Graphics.Blit(src, dest, mat)", System.StringComparison.Ordinal);
		int blitFin = blitBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(gpu, Is.GreaterThan(0));
		Assert.That(blitFin, Is.GreaterThan(gpu));
		Assert.That(blitBody.Substring(blitFin), Does.Contain("ReleaseTemporary(standIn)"));
	}
}
