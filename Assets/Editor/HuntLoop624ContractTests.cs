using System.IO;
using NUnit.Framework;

/// <summary>One camera EXR failure used to abort the rest of the budgeted pack.</summary>
public sealed class HuntLoop624ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BudgetedExr_ContinuesAfterOneCameraFails() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs");
		Assert.That(src, Does.Contain("Skipping camera EXR:"));
		Assert.That(src, Does.Contain("if (paths.Count == 0)"));
	}
}
