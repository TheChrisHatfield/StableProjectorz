using System.IO;
using NUnit.Framework;

/// <summary>One generation whose post-load bind threw stopped every later generation from binding.</summary>
public sealed class HuntLoop648ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenerationBind_ContinuesAfterOneFailure() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("if (_genSL == null) return;"));
		Assert.That(src, Does.Contain("[GenData2D_Archive] OnAfter_AllLoaded failed:"));
	}
}
