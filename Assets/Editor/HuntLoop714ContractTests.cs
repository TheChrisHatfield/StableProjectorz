using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing video NO button so the rest of setup still runs.</summary>
public sealed class HuntLoop714ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt714_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_video_NO_button != null)"));
		Assert.That(src, Does.Contain(@"_video_NO_button.onClick.AddListener( OnVideo_Disliked );"));
	}
}
