using System.IO;
using NUnit.Framework;

public sealed class HuntLoop413ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop413_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("GenData2D_Archive.instance?.DisposeGenerationData(guid);"));
	}
}
