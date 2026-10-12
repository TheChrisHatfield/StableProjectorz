using System.IO;
using NUnit.Framework;

/// <summary>A scheduler with a null or empty name still became a blank dropdown option.</summary>
public sealed class HuntLoop653ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SchedulerList_SkipsEmptyName() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(scheduler.name)) continue;"));
		Assert.That(src, Does.Not.Contain("new TMP_Dropdown.OptionData(scheduler.name ?? \"\")"));
	}
}
