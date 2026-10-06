using System.IO;
using NUnit.Framework;

/// <summary>Project texture reload threw when a data-folder image was locked.</summary>
public sealed class HuntLoop589ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectTextureLoad_DropsUnreadableBytes() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("try { texBytes = File.ReadAllBytes(path); }"));
		Assert.That(src, Does.Contain("try { rtBytes = File.ReadAllBytes(path); }"));
	}
}
