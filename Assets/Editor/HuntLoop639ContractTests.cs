using System.IO;
using NUnit.Framework;

/// <summary>One unreadable key in the generation dictionary stopped every later generation from loading.</summary>
public sealed class HuntLoop639ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenerationDictionary_SkipsUnreadableKeys() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("if (!Guid.TryParse(kvp.Key, out Guid guid)) continue;"));
	}
}
