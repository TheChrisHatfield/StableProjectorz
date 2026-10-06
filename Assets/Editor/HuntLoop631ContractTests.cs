using System.IO;
using NUnit.Framework;

/// <summary>A throw during layer collapse left the collapsing flag set, so later paint injection stayed skipped.</summary>
public sealed class HuntLoop631ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Collapse_ClearsFlagIfCompositeThrows() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		int flag = src.IndexOf("_isCollapsingLayers = true;", System.StringComparison.Ordinal);
		int fin = src.IndexOf("_isCollapsingLayers = false;", System.StringComparison.Ordinal);
		Assert.That(flag, Is.GreaterThan(0));
		Assert.That(src.IndexOf("finally", flag, System.StringComparison.Ordinal), Is.GreaterThan(flag));
		Assert.That(fin, Is.GreaterThan(flag));
	}
}
