using System.IO;
using NUnit.Framework;

/// <summary>
/// A missing status label during /progress threw and stopped the progress poll for that generation.
/// </summary>
public sealed class HuntLoop125ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProgressPoll_SurvivesMissingStatusAndCallbackThrow() {
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(helper, Does.Contain("Viewport_StatusText.instance?.ReportProgress( progressTotal );"));
		Assert.That(helper, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(progressMsg, isTextETA, textVisibleDur:999999, progressVisibility:true );"));
		string sender = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_NetworkSender.cs");
		Assert.That(sender, Does.Contain("try { _onProgress?.Invoke(request); }"));
	}
}
