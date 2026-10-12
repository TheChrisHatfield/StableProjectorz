using System.IO;
using NUnit.Framework;

/// <summary>Matching a ControlNet basename threw when a dropdown option was null.</summary>
public sealed class HuntLoop666ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetBaseNameMatch_SkipsNullOption() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("opt != null && opt.text == wanted"));
		Assert.That(src, Does.Contain("opt != null && string.Equals(ControlNetModelBaseName(opt.text)"));
	}
}
