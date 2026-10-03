using System.IO;
using NUnit.Framework;

/// <summary>
/// A failed Comfy /prompt used to read a missing body and skip the error callback.
/// </summary>
public sealed class HuntLoop122ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptFailure_ReportsWithoutReadingAMissingBody() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Cryptomatte", "CryptomatteComfyApply.cs");
		Assert.That(src, Does.Contain("string detail = req.downloadHandler != null ? req.downloadHandler.text : null;"));
		Assert.That(src, Does.Contain("onErr?.Invoke(\"Comfy /prompt failed: \" + req.error + \" \" + (detail ?? \"\"));"));
	}
}
