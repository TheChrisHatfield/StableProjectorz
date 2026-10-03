using System.IO;
using NUnit.Framework;

public sealed class HuntLoop145ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Img2ImgAfterRequest_StillNotifiesWhenArchiveMissing() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		int i = src.IndexOf("void OnAfterRequested_img2img()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(520, src.Length - i));
		Assert.That(body, Does.Contain("if (archive == null)"));
		Assert.That(body, Does.Contain("_Act_img2img_requested?.Invoke(null)"));
	}
}
