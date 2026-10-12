using System.IO;
using NUnit.Framework;

/// <summary>Listing schedulers threw when a dropdown option was null.</summary>
public sealed class HuntLoop665ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SchedulerListNames_SkipsNullOption() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs");
		Assert.That(src, Does.Contain("if (opt == null || string.IsNullOrEmpty(opt.text)) continue;"));
	}
}
