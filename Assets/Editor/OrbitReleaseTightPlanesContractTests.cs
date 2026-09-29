using System.IO;
using NUnit.Framework;

public sealed class OrbitReleaseTightPlanesContractTests {
	[Test]
	public void AfterGenerate_ReleasesOrbitAndRefreshesTightPlanes(){
		string mgr = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"));
		Assert.That(mgr, Does.Contain("void ReleaseOrbitToTraditional()"));
		Assert.That(mgr, Does.Contain("void RefreshTightPlanesAfterPose()"));
		Assert.That(mgr, Does.Contain("tightNearPlane"));
		string ribbon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs"));
		Assert.That(ribbon, Does.Contain("ReleaseOrbitToTraditional"));
	}
}
