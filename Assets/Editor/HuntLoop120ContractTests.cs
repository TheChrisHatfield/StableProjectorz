using System.IO;
using NUnit.Framework;

/// <summary>
/// ControlNet and sysinfo fetch loops yield the parse callback. A bad body used to throw and stop the loop.
/// </summary>
public sealed class HuntLoop120ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetAndSysInfo_ParseReturnsNull() {
		string cn = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(cn, Does.Contain("if (parsed == null) { success = false; return; }"));
		Assert.That(cn, Does.Contain("string body = request.downloadHandler != null ? request.downloadHandler.text : null;"));
		string sys = Read("Assets", "_gm", "Features", "StableDiffusion", "SD_SysInfo_MGR.cs");
		Assert.That(sys, Does.Contain("if (string.IsNullOrWhiteSpace(jsonString)) return null;"));
		Assert.That(sys, Does.Contain("if (parsed == null) { success = false; return; }"));
	}
}
