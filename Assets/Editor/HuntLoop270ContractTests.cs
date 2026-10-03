using System.IO;
using NUnit.Framework;

public sealed class HuntLoop270ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt270_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Klein", "SD_KleinStructureChannel.cs");
		Assert.That(src, Does.Contain(@"	                Viewport_StatusText.instance?.ShowStatusText("));
	}
}
