using System.IO;
using NUnit.Framework;

/// <summary>Channel count counted every R/G/B/A letter, so R8G8B8A8 looked like seven channels.</summary>
public sealed class HuntLoop620ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ChannelCount_UsesComponentCount() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("GraphicsFormatUtility.GetComponentCount(tex.graphicsFormat)"));
		Assert.That(src, Does.Not.Contain("Regex.Matches(formatString"));
	}
}
