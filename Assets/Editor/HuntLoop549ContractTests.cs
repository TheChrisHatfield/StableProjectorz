using System.IO;
using NUnit.Framework;

/// <summary>Middle-mouse pan evaluated a missing aspect curve.</summary>
public sealed class HuntLoop549ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Pan_UsesUnitAspectScaleWithoutCurve() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraPanning.cs");
		Assert.That(src, Does.Contain("_panSpeed01_viaAspect != null ? _panSpeed01_viaAspect.Evaluate(aspectRatio) : 1f"));
	}
}
