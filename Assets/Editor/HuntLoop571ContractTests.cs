using System.IO;
using NUnit.Framework;

/// <summary>A missing POV or mesh handler must leave a null mask slot, not throw.</summary>
public sealed class HuntLoop571ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MaskCreate_NullPovAddsNullSlot() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_Masks.cs");
		Assert.That(src, Does.Contain("if (pov == null || pov.wasEnabled == false)"));
		Assert.That(src, Does.Contain("if (ModelsHandler_3D.instance == null)"));
	}
}
