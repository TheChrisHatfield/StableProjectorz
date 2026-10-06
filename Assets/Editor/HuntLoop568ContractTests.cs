using System.IO;
using NUnit.Framework;

/// <summary>Projection frustum aspect must match the generated image before the pin shift.</summary>
public sealed class HuntLoop568ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Projection_UsesGenerationAspectBeforePinShift() {
		string proj = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs");
		Assert.That(proj, Does.Contain("_projectionCamera.aspect = aspect;"));
		string help = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs");
		Assert.That(help, Does.Contain("_cam.aspect = aspect;"));
		Assert.That(help, Does.Contain("genData.camera_aspect()"));
	}
}
