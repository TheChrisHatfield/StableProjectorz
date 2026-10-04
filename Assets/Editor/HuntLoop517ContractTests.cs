using System.IO;
using NUnit.Framework;

public sealed class HuntLoop517ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop517_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Contain("GenData2D_Archive.instance?.OnTerminatedGeneration(_latestGenData);"));
	}
}
