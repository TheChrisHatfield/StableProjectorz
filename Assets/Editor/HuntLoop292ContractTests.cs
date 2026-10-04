using System.IO;
using NUnit.Framework;

public sealed class HuntLoop292ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop292_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs");
		Assert.That(src, Does.Contain("Gen3D_API.instance?.StartGeneration(Gen3D_API.GenerateWhat.retexture, all_values, callbacks);"));
	}
}
