using System.IO;
using NUnit.Framework;

/// <summary>UV warp speed evaluated a missing high-FOV curve every frame.</summary>
public sealed class HuntLoop551ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UvWarp_UsesUnitHighFovWhenCurveMissing() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "UserCameras_UV_warp_Helper.cs");
		Assert.That(src, Does.Contain("_highFovSpeedCurve != null ? _highFovSpeedCurve.Evaluate(_warp_into_uv01) : 1f"));
	}
}
