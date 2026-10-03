using System.IO;
using NUnit.Framework;

/// <summary>
/// Sphere-gen progress and error cleanup assumed the status label and the archive.
/// A throw there skipped disposing the failed sphere renders.
/// </summary>
public sealed class HuntLoop138ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SphereGen_ProgressAndCleanupSurviveMissingUi() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(src, Does.Contain("if (request == null) return;"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ReportProgress( progressTotal )"));
		Assert.That(src, Does.Contain("archive?.DisposeGenerationData"));
		Assert.That(src, Does.Not.Contain("GenData2D_Archive.instance.DisposeGenerationData"));
	}
}
