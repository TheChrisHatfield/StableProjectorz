using System.IO;
using NUnit.Framework;

/// <summary>A new view camera texture with no size still allocated depth and mesh-id targets.</summary>
public sealed class HuntLoop574ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewCam_SkipsDepthAllocWhenRtIsEmpty() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR_CamTextures.cs");
		Assert.That(src, Does.Contain("if (rt == null || rt.width < 1 || rt.height < 1) return;"));
	}
}
