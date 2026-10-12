using System.IO;
using NUnit.Framework;

/// <summary>One null scheduler aborted the dropdown and selection restore.</summary>
public sealed class HuntLoop648ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SchedulerList_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs");
		Assert.That(src, Does.Contain("if (scheduler == null) continue;"));
		Assert.That(src, Does.Contain("newOptions.FindIndex(opt => opt.text == previousSelection)"));
		Assert.That(src, Does.Not.Contain("Array.FindIndex(_listOfSchedulers.schedulers"));
	}
}
