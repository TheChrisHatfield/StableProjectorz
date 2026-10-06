using System.IO;
using NUnit.Framework;

/// <summary>A budgeted texture-array export cleared whatever render target was active when it started.</summary>
public sealed class HuntLoop616ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BudgetedReadback_RestoresPreviousTarget() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("RenderTexture prevActive = RenderTexture.active;"));
		Assert.That(src, Does.Contain("RenderTexture.active = prevActive;"));
	}
}
