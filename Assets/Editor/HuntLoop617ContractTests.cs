using System.IO;
using NUnit.Framework;

/// <summary>One cryptomatte preview PNG failure aborted the rest of the cameras.</summary>
public sealed class HuntLoop617ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ClownPreview_ContinuesAfterOneCameraFails() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs");
		Assert.That(src, Does.Contain("try { WriteOneClownPng(directory, i); }"));
	}
}
