using System.IO;
using NUnit.Framework;

/// <summary>Settings UV warp speed evaluated a missing curve.</summary>
public sealed class HuntLoop552ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SettingsWarp_ReturnsOneWithoutCurve() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("_warpSpeed_curve != null ? _warpSpeed_curve.Evaluate(_uvWarpSpeed01) : 1f"));
	}
}
