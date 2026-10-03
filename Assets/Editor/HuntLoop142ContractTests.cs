using System.IO;
using NUnit.Framework;

public sealed class HuntLoop142ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DeleteLastAndIconGroupDestroy_SurviveMissingArchive() {
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		string list = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(hub, Does.Contain("GenData2D_Archive.instance?.DisposeGenerationData(guid)"));
		Assert.That(list, Does.Contain("GenData2D_Archive.instance?.DisposeGenerationData(guid)"));
	}
}
