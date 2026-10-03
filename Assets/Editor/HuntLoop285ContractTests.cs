using System.IO;
using NUnit.Framework;

public sealed class HuntLoop285ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt285_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_WeightFileImport.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ReportProgress(0f);"));
	}
}
