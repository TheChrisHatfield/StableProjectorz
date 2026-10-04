using System.IO;
using NUnit.Framework;

public sealed class HuntLoop293ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop293_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs");
		Assert.That(src, Does.Contain("Art2D_IconsUI_List.instance?.ImportCustomImages(GenerationData_Kind.UvTextures_FromFile, textures_list);"));
	}
}
