using System.IO;
using NUnit.Framework;

public sealed class HuntLoop296ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop296_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Icon3D_ContextMenu.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.ExportModel();"));
	}
}
