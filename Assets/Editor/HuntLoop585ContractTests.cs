using System.IO;
using NUnit.Framework;

/// <summary>Skybox viewport aspect divided by a zero-height view.</summary>
public sealed class HuntLoop585ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Skybox_UsesSquareAspectWhenViewHasNoHeight() {
		string src = Read("Assets", "_gm", "Features", "Icons", "SkyboxBackground_MGR.cs");
		Assert.That(src, Does.Contain("viewRect.height > 1e-4f ? viewRect.width / (float)viewRect.height : 1f"));
	}
}
