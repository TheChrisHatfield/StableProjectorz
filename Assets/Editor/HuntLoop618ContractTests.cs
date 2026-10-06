using System.IO;
using NUnit.Framework;

/// <summary>An unreadable collapse slice threw out of GetPixels and skipped the collapse cleanup.</summary>
public sealed class HuntLoop618ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CollapseRead_CatchesUnreadableSlice() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs");
		Assert.That(src, Does.Contain("Collapse: could not read slice pixels:"));
		Assert.That(src, Does.Contain("Collapse mask: could not read slice pixels:"));
	}
}
