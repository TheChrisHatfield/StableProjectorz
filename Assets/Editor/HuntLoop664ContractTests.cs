using System.IO;
using NUnit.Framework;

/// <summary>Scheduler name pick threw when a dropdown option was null.</summary>
public sealed class HuntLoop664ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SchedulerSelect_KeepsNullOptionSlot() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs");
		Assert.That(src, Does.Contain("labels.Add(opt != null ? opt.text : null);"));
	}
}
