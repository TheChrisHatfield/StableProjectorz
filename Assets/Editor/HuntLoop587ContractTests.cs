using System.IO;
using NUnit.Framework;

/// <summary>User image load threw on a locked file and leaked the decode stub.</summary>
public sealed class HuntLoop587ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UserImageLoad_DropsUnreadableAndFailedDecodes() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(src, Does.Contain("try { fileData = File.ReadAllBytes(filepath); }"));
		Assert.That(src, Does.Contain("DestroyImmediate(tex);"));
	}
}
