using System.IO;
using NUnit.Framework;

public sealed class HuntLoop269ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt269_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_WeightFileImport.cs");
		Assert.That(src, Does.Contain(@"			Viewport_StatusText.instance?.ShowStatusText(msg, false, showProgress ? 12f : 4f, showProgress);"));
	}
}
