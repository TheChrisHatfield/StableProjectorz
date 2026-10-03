using System.IO;
using NUnit.Framework;

public sealed class HuntLoop154ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RestartSdAttention_NullSafeDimension() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Restart_SD_Webui_Attention_UI.cs");
		Assert.That(src, Does.Contain("DimensionMode_MGR.instance == null ||"));
	}
}
