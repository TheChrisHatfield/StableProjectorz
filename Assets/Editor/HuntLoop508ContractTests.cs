using System.IO;
using NUnit.Framework;

public sealed class HuntLoop508ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop508_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("GenData2D_Archive.instance?.WillGenerate(genData);"));
	}
}
