using NUnit.Framework;
using UnityEngine;
using spz;

/// <summary>
/// Download_MGR must not stay "downloading" forever after its setup step fails synchronously
/// (Unity runs the coroutine up to its first yield inside StartCoroutine). Otherwise the catalog row
/// waits on IsDownloading and every retry of the same URL is silently ignored until a manual Cancel.
/// docs/specs/download-manager-2 (install / uninstall / reinstall in one session).
/// </summary>
public sealed class DownloadMgrSyncFailContractTests {

	[Test]
	public void DownloadFile_SyncSetupFailure_DoesNotLeaveUrlMarkedDownloading(){
		var go = new GameObject("dm-sync-fail-test");
		try {
			var mgr = go.AddComponent<Download_MGR>();
			string url = "http://127.0.0.1:9/never-used.zip";
			// NUL in the path makes Directory.CreateDirectory throw synchronously inside the coroutine's first step.
			string badPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dm2-bad\0", "x.zip");
			mgr.DownloadFile(url, badPath, null, false);
			Assert.That(mgr.IsDownloading(url), Is.False,
				"A failed-to-start download must not report as in flight.");
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void DownloadFile_SyncSetupFailure_AllowsRetryOfSameUrl(){
		var go = new GameObject("dm-sync-retry-test");
		try {
			var mgr = go.AddComponent<Download_MGR>();
			string url = "http://127.0.0.1:9/retry.zip";
			string badPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dm2-bad\0", "x.zip");
			int failures = 0;
			System.Action<float> onProgress = p => { if (p < 0f) { failures++; } };
			mgr.DownloadFile(url, badPath, onProgress, false);
			mgr.DownloadFile(url, badPath, onProgress, false);
			// Each call must actually start and report its failure. The old bug swallowed the second call (failures == 1).
			Assert.That(failures, Is.EqualTo(2), "second DownloadFile for the same URL must not be swallowed as 'already downloading'.");
			Assert.That(mgr.IsDownloading(url), Is.False);
		} finally {
			Object.DestroyImmediate(go);
		}
	}
}
