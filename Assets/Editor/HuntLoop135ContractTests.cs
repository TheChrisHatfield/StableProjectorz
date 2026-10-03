using System.IO;
using NUnit.Framework;

/// <summary>
/// The tileable toggle submitted options and wrote tiling with no null check.
/// </summary>
public sealed class HuntLoop135ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TileableToggle_SkipsMissingSenderAndToggle() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "SD_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("if (opt == null || _tileableInpaint == null) return;"));
		int i = src.IndexOf("void OnTileableToggle", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(180, src.Length - i));
		Assert.That(body, Does.Contain("SD_Options_Fetcher.instance?.SubmitOptions_Asap()"));
		Assert.That(body, Does.Not.Contain("SD_Options_Fetcher.instance.SubmitOptions_Asap()"));
	}
}
