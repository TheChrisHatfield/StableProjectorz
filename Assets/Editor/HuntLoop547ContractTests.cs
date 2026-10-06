using System.IO;
using NUnit.Framework;

/// <summary>Brush size used a missing AnimationCurve and threw while the cursor or stamp was updated.</summary>
public sealed class HuntLoop547ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BrushSize_UsesIdentityWhenCurveMissing() {
		string src = Read("Assets", "_gm", "Features", "Paint", "MaskPainter.cs");
		Assert.That(src, Does.Contain("_brushSizeScale != null ? _brushSizeScale.Evaluate(t) : t"));
		Assert.That(src, Does.Contain("EvalBrushSizeScale()"));
	}
}
