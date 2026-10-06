using System.IO;
using NUnit.Framework;

/// <summary>A projector whose saved generation guid was not a guid threw during load.</summary>
public sealed class HuntLoop637ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectorLoad_SkipsUnreadableGenGuid() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs");
		Assert.That(src, Does.Contain("!Guid.TryParse(_loadedSL.genGUID, out Guid genGuid)"));
	}
}
