using System.IO;
using NUnit.Framework;

/// <summary>Grid cell size divided by a zero screen or authored aspect.</summary>
public sealed class HuntLoop594ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GridCells_UseUnitRatioWhenAspectIsZero() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Resizing the UI", "GridLayoutGroupContentResizer.cs");
		Assert.That(src, Does.Contain("Screen.height > 0 ? Screen.width / (float)Screen.height : 1f"));
		Assert.That(src, Does.Contain("if (Mathf.Abs(ratio) < 1e-4f) ratio = 1f;"));
	}
}
