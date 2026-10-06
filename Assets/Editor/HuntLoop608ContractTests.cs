using System.IO;
using NUnit.Framework;

/// <summary>Orbit pivot depth sampling treated a failed readback as a crash instead of empty space.</summary>
public sealed class HuntLoop608ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OrbitDepthSample_FailsClosedAndRestoresTarget() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit_ClickPivot.cs");
		Assert.That(src, Does.Contain("catch (System.Exception)"));
		Assert.That(src, Does.Contain("return 1f;"));
		Assert.That(src, Does.Contain("RenderTexture.active = originalActive;"));
	}
}
