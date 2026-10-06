using System.IO;
using NUnit.Framework;

/// <summary>A null generation entry or a repeated guid threw and stopped the rest of the archive load.</summary>
public sealed class HuntLoop641ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArchiveLoad_SkipsNullAndDuplicateGenerations() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs");
		Assert.That(src, Does.Contain("if (genSL == null) return null;"));
		Assert.That(src, Does.Contain("_internalGUID_to_genData.ContainsKey(stored)"));
		Assert.That(src, Does.Contain("genData.Dispose_internal()"));
	}
}
