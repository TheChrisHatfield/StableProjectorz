using System.IO;
using NUnit.Framework;

public sealed class HuntLoop143ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UvMode_LmbReservedForPaint_MmbForNavigate() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_PinsZone_UI.cs");
		Assert.That(src, Does.Contain("isLMBpressed && is_dimension_uv"));
		Assert.That(src, Does.Contain("isMMBpressed && is_dimension_uv"));
		Assert.That(src, Does.Not.Contain("if(is_dimension_uv){ return; }//no draggnig"));
	}
}
