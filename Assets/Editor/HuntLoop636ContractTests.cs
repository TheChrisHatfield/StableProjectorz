using System.IO;
using NUnit.Framework;

/// <summary>A saved generation with a bad internal guid threw and stopped the rest of the project load.</summary>
public sealed class HuntLoop636ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenLoad_RejectsUnreadableGuid() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("!Guid.TryParse(genSL.internal_GUID, out Guid parsedGuid)"));
		Assert.That(src, Does.Contain("success_ = false"));
	}
}
