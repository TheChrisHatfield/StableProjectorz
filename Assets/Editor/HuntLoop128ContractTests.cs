using System.IO;
using NUnit.Framework;

/// <summary>
/// Starting, finishing, and cancelling a generation called the status label before the button state changed.
/// A missing label threw and left Gen Art stuck.
/// </summary>
public sealed class HuntLoop128ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenerationLifecycle_StatusTextIsOptional() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ReportProgress(0)"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(statusMsg"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(genCompleted_text"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Cancelled before request was sent.\""));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Cancelling the generation...\""));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Interrupted the generation.\""));
		Assert.That(src, Does.Not.Contain("Viewport_StatusText.instance.ReportProgress"));
		Assert.That(src, Does.Not.Contain("Viewport_StatusText.instance.ShowStatusText"));
	}
}
