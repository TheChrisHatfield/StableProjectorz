using System.IO;
using NUnit.Framework;

public sealed class HuntLoop286ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt286_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_WeightFileImport.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ReportProgress(1f);"));
	}
}
