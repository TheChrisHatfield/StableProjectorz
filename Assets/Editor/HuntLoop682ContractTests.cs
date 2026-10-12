using System.IO;
using NUnit.Framework;

/// <summary>The projection-mask workflow toggle threw on Awake when it was unbound.</summary>
public sealed class HuntLoop682ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjMaskRibbon_SkipsMissingToggle() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_ProjMask_UI.cs");
		Assert.That(src, Does.Contain("public bool isOn => _toggle != null && _toggle.isOn;"));
		Assert.That(src, Does.Contain("if (_toggle == null) return;"));
	}
}
