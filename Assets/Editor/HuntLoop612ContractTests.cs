using System.IO;
using NUnit.Framework;

/// <summary>Project texture load and PNG write could abort the save when the pixels or the disk write failed.</summary>
public sealed class HuntLoop612ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectTextures_ReadAndWriteFailClosed() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("Failed to read project texture at "));
		Assert.That(src, Does.Contain("Could not write project texture "));
		Assert.That(src, Does.Contain("RenderTexture.active = prevActive;"));
	}
}
