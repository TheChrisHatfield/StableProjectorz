using System.IO;
using NUnit.Framework;

/// <summary>Depth camera aspect used a zero-height target.</summary>
public sealed class HuntLoop580ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DepthCamera_SkipsEmptyAspect() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Depth", "Depth_UserCamera.cs");
		Assert.That(src, Does.Contain("depthCam_RT_R32_linear.height < 1"));
		Assert.That(src, Does.Contain("rt.height < 1 || _camera == null"));
	}
}
