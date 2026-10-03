using System.IO;
using NUnit.Framework;

/// <summary>
/// An empty or bad /options body left the poll stuck, and a restart could post the previous checkpoint.
/// </summary>
public sealed class HuntLoop115ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OptionsPoll_SkipsHoldAndBadBody() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs");
		Assert.That(src, Does.Contain("if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) yield break;"));
		Assert.That(src, Does.Contain("if (parsed == null)"));
		Assert.That(src, Does.Contain("if (currentOptions == null)"));
	}
}
