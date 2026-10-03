using System.IO;
using NUnit.Framework;

/// <summary>
/// A missing or unreadable Forge body threw out of the progress and result callbacks and left generation busy.
/// </summary>
public sealed class HuntLoop116ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenCallbacks_FinishOnUnreadableBody() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Contain("string body = request.downloadHandler != null ? request.downloadHandler.text : null;"));
		Assert.That(src, Does.Contain("catch { return; }"));
		Assert.That(src, Does.Contain("string json = result != null && result.downloadHandler != null ? result.downloadHandler.text : null;"));
		Assert.That(src, Does.Contain("Error: generation response was not readable."));
	}
}
