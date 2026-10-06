using System.IO;
using NUnit.Framework;

/// <summary>Collapse walked a null layer slot before it checked visibility.</summary>
public sealed class HuntLoop558ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Collapse_SkipsNullLayerSlots() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs");
		Assert.That(src, Does.Contain("if (l != null && l.Visible && l.Content != null && l.Content.texArray != null)"));
	}
}
