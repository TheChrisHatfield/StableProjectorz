using System.IO;
using NUnit.Framework;

public sealed class HuntLoop232ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HttpMeshImport_GuardsHandler() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D not ready"));
	}
}
