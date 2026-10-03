using System.IO;
using NUnit.Framework;

public sealed class HuntLoop173ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ScreenshotAdded_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Screenshot added\""));
	}
}
