using System.IO;
using NUnit.Framework;

/// <summary>Click-pivot recenter evaluated a missing speed curve.</summary>
public sealed class HuntLoop550ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Recenter_UsesUnitCurveWhenMissing() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit_ClickPivot.cs");
		Assert.That(src, Does.Contain("_recenterOnPivot_speedCurve != null ? _recenterOnPivot_speedCurve.Evaluate(elapsed) : 1f"));
	}
}
