using System.IO;
using NUnit.Framework;

/// <summary>
/// Gen Art enable polls has_Depth every frame. A missing workflow ribbon must not throw.
/// </summary>
public sealed class HuntLoop57ContractTests {

	[Test]
	public void GenArtDepthGate_NullRibbons_ReturnFalse() {
		string hub = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs"));
		int gateAt = hub.IndexOf("bool has_Depth_or_Norm_or_RefOnly()");
		int gateEnd = hub.IndexOf("public void Generate(", gateAt);
		Assert.That(gateAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(gateEnd, Is.GreaterThan(gateAt));
		string body = hub.Substring(gateAt, gateEnd - gateAt);
		Assert.That(body, Does.Contain("if (workflow == null) return false"));
		Assert.That(body, Does.Contain("workflowOptions != null && workflowOptions.ignoreDepthOrNormals"));
		Assert.That(body, Does.Not.Contain("WorkflowRibbon_UI.instance.isMode_using_img2img()"));
		Assert.That(body, Does.Not.Contain("TryHealFamilyMismatchedModels"));
	}
}
