using System.IO;
using NUnit.Framework;

/// <summary>Layout aspect divided height by a zero ratio.</summary>
public sealed class HuntLoop593ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void LayoutAspect_UsesUnitRatioWhenAspectIsZero() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Resizing the UI", "LayoutElem_AspectRatio.cs");
		Assert.That(src, Does.Contain("Mathf.Abs(_aspectRatio) < 1e-4f ? 1f : _aspectRatio"));
	}
}
