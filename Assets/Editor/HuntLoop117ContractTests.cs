using System.IO;
using NUnit.Framework;

/// <summary>
/// A successful update check with an empty body indexed a null string and threw.
/// </summary>
public sealed class HuntLoop117ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UpdateCheck_SkipsEmptyBody() {
		string src = Read("Assets", "_gm", "Features", "Intro Panels", "Version Popup UI", "CheckForUpdates_MGR.cs");
		Assert.That(src, Does.Contain("if (www == null || www.result != UnityWebRequest.Result.Success){ return false; }"));
		Assert.That(src, Does.Contain("string responseText = www.downloadHandler != null ? www.downloadHandler.text : null;"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(responseText)){ return false; }"));
	}
}
