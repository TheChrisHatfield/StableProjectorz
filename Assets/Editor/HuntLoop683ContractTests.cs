using System.IO;
using NUnit.Framework;

/// <summary>The SD options ribbon threw on Awake when a tileable toggle or rethink slider was unbound.</summary>
public sealed class HuntLoop683ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void WorkflowOptions_SkipsMissingTileableAndSliders() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "SD_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("if (_tileableInpaint != null)"));
		Assert.That(src, Does.Contain("if (_reThink_slider != null)"));
		Assert.That(src, Does.Contain("if (_blur_slider != null)"));
		Assert.That(src, Does.Contain("if (_edgeThresh_slider != null)"));
	}
}
