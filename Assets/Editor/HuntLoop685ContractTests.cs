using System.IO;
using NUnit.Framework;

/// <summary>Keep the camera info line updating when rotation text, field-of-view text, or the content camera is missing.</summary>
public sealed class HuntLoop685ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt685_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Info", "Camera_InfoText_UI.cs");
		Assert.That(src, Does.Contain(@"if (_cam_infoText_rot != null)"));
		Assert.That(src, Does.Contain(@"if (_cam_infoText_fov != null && myContentCam.myCamera != null)"));
	}
}
