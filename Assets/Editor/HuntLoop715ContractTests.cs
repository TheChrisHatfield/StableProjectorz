using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing video retry button so the rest of setup still runs.</summary>
public sealed class HuntLoop715ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt715_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_video_retry_button != null)"));
		Assert.That(src, Does.Contain(@"_video_retry_button.onClick.AddListener( OnVideoRetry );"));
		Assert.That(src, Does.Contain(@"if (_videoPreview_go != null) _videoPreview_go.gameObject.SetActive(false);"));
	}
}
