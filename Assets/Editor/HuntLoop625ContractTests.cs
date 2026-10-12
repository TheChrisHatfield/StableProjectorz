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
}
