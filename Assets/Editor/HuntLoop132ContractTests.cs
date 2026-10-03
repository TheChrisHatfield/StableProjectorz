using System.IO;
using NUnit.Framework;

/// <summary>
/// ControlNet refresh indexed a negative dropdown value and aborted the rebuilt list.
/// </summary>
public sealed class HuntLoop132ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetRefresh_RejectsNegativeIndex() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("bool indexOk = prevIx >= 0 && prevIx < dropdown.options.Count"));
		Assert.That(src, Does.Contain("bool changed = !indexOk"));
	}
}
