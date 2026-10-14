using System.IO;
using NUnit.Framework;

/// <summary>
/// Screenshot drag frame divided by parent lossyScale. A zero axis became Infinity and the frame exploded.
/// </summary>
public sealed class HuntLoop107ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ScreenshotFrame_SkipsZeroParentScale() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Screenshot", "Screenshot_MGR.cs");
		Assert.That(src, Does.Contain("float InvAxis(float s) => Mathf.Abs(s) > 0.0001f ? 1f / s : 1f;"));
		Assert.That(src, Does.Not.Contain("1f / parentScale.x"));
	}

	[Test]
	public void ScreenshotUpdate_SkipsMissingFrameImage() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Screenshot", "Screenshot_MGR.cs");
		int update = src.IndexOf("void Update()");
		int frame = src.IndexOf("void Update_FrameImage");
		Assert.That(update, Is.GreaterThan(0));
		Assert.That(frame, Is.GreaterThan(update));
		string body = src.Substring(update, frame - update);
		Assert.That(body, Does.Contain("if (_frameImage_moveMe != null)"));
		Assert.That(body, Does.Contain("size_px.x<16 && size_px.y<16"));
		Assert.That(body, Does.Not.Contain("size_px.x<16  &&  size_px.x<16"));
	}
}
