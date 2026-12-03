using System;
using System.IO;
using NUnit.Framework;

/// <summary>
/// (1) A GET that stops receiving bytes must abort instead of freezing the catalog row at some %.
/// (2) Uninstall must not delete the pack folder while an unzip worker can still write into it.
/// </summary>
public sealed class DownloadStallAndUninstallRaceContractTests {

	static string Read(params string[] parts) {
		string path = Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts));
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void Download_MGR_AbortsStalledGet() {
		string src = Read("Assets", "_gm", "_Core", "IO", "Download", "Download_MGR.cs");
		Assert.That(src, Does.Contain("StallTimeoutSeconds"));
		Assert.That(src, Does.Contain("request.downloadedBytes"));
		Assert.That(src, Does.Contain("request.Abort();"));
		int stall = src.IndexOf("Stall watchdog", StringComparison.Ordinal);
		int loopEnd = src.IndexOf("if (request.result != UnityWebRequest.Result.Success)", stall, StringComparison.Ordinal);
		Assert.That(stall, Is.GreaterThan(0));
		Assert.That(loopEnd, Is.GreaterThan(stall), "watchdog must sit inside the download loop before the result check");
	}

	[Test]
	public void Uninstall_WaitsForUnzipWorkers() {
		string src = Read("Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs");
		Assert.That(src, Does.Contain("extractWorkersRunning"));
		Assert.That(src, Does.Contain("Interlocked.Increment(ref job.extractWorkersRunning)"));
		Assert.That(src, Does.Contain("Interlocked.Decrement(ref job.extractWorkersRunning)"));
		int finish = src.IndexOf("void FinishUninstallFolderRoute(", StringComparison.Ordinal);
		int guard = src.IndexOf("Volatile.Read(ref job.extractWorkersRunning)", finish, StringComparison.Ordinal);
		int delete = src.IndexOf("DownloadManager2Paths.TryDeleteExtractTree(abs, app)", finish, StringComparison.Ordinal);
		Assert.That(guard, Is.GreaterThan(finish));
		Assert.That(delete, Is.GreaterThan(guard), "folder delete must run after the worker-count guard");
	}
}
