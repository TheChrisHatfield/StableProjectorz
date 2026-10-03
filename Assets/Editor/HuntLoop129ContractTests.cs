using System.IO;
using NUnit.Framework;

/// <summary>
/// Interrupt cleanup called the generation archive before re-enabling Gen Art.
/// A missing archive threw and left the button busy.
/// </summary>
public sealed class HuntLoop129ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void InterruptFinish_SkipsMissingArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Contain("var archive = GenData2D_Archive.instance;"));
		Assert.That(src, Does.Contain("if (archive != null)"));
		Assert.That(src, Does.Not.Contain("GenData2D_Archive.instance.OnTerminatedGeneration"));
	}
}
