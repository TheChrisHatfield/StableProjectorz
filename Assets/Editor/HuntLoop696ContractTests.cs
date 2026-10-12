using System.IO;
using NUnit.Framework;

/// <summary>Keep the other 3D video previews when one video player is missing.</summary>
public sealed class HuntLoop696ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt696_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_videoPlayer_gauss != null)"));
		Assert.That(src, Does.Contain(@"if (_videoPlayer_mesh != null)"));
		Assert.That(src, Does.Contain(@"if (_videoPlayer_radiance != null)"));
	}
}
