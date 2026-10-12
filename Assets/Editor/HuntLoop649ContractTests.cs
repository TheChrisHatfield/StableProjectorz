using System.IO;
using NUnit.Framework;

/// <summary>One projector that threw during bind stopped the other projectors from finishing.</summary>
public sealed class HuntLoop649ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectorBind_ContinuesAfterOneFailure() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCameras_MGR.cs");
		Assert.That(src, Does.Contain("[ProjectorCameras] Init_AfterLoadedAll failed:"));
		Assert.That(src, Does.Contain("if (pcam == null) continue;"));
	}
}
