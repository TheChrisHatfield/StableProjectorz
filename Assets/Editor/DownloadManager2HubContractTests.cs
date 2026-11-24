using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Phase 1 hub: persistent singleton next to Download_MGR; one job per extract_path.
/// Spec: docs/specs/download-manager-2.
/// </summary>
public sealed class DownloadManager2HubContractTests {

	static string HubPath => Path.Combine(
		Directory.GetCurrentDirectory(),
		"Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs");

	static string DownloadMgrPath => Path.Combine(
		Directory.GetCurrentDirectory(),
		"Assets", "_gm", "_Core", "IO", "Download", "Download_MGR.cs");

	[Test]
	public void HubFile_SitsBesideDownloadMgr(){
		Assert.That(File.Exists(HubPath), Is.True);
		Assert.That(File.Exists(DownloadMgrPath), Is.True);
		Assert.That(Path.GetDirectoryName(HubPath), Is.EqualTo(Path.GetDirectoryName(DownloadMgrPath)));
	}

	[Test]
	public void HubSource_DoesNotOwnDownloadFile(){
		string src = File.ReadAllText(HubPath);
		Assert.That(src, Does.Contain("ObserveOrAttach"));
		Assert.That(src, Does.Contain("class DownloadManager2"));
		Assert.That(src, Does.Not.Contain("DownloadFile("));
		Assert.That(src, Does.Not.Contain("UnityWebRequest"));
		Assert.That(src, Does.Contain("DestroyImmediate(this)"));
		Assert.That(src, Does.Contain("CancelDownload"));
		Assert.That(src, Does.Contain("HideFlags.DontSave"));
		Assert.That(src, Does.Contain("cmdPid == 0"));
		Assert.That(src, Does.Contain("PhaseCancelled"));
		Assert.That(src, Does.Contain("if(job.cmdPid == 0){ return; }"));
	}

	[Test]
	public void ObserveOrAttach_MissingExtractOrZip_Refused(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("", "pack.zip", "Trellis", "https://x"), Is.False);
		Assert.That(table.ObserveOrAttach("gen3d/trellis", "", "Trellis", "https://x"), Is.False);
		Assert.That(table.ObserveOrAttach(null, "pack.zip", "Trellis", "https://x"), Is.False);
		Assert.That(table.Count, Is.EqualTo(0));
	}

	[Test]
	public void ObserveOrAttach_SameExtractPath_DoesNotDuplicate(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("Build_IL2CPP/gen3d/trellis", "t.zip", "Trellis", "https://info"), Is.True);
		Assert.That(table.ObserveOrAttach(@"Build_IL2CPP\gen3d\trellis\", "t.zip", "Trellis", "https://info"), Is.True);
		Assert.That(table.Count, Is.EqualTo(1));
		Assert.That(table.IsHubAttached("Build_IL2CPP/gen3d/trellis"), Is.True);
	}

	[Test]
	public void ObserveOrAttach_TwoExtractPaths_TwoDialogues(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/a", "a.zip", "A", "https://a"), Is.True);
		Assert.That(table.ObserveOrAttach("gen3d/b", "b.zip", "B", "https://b"), Is.True);
		Assert.That(table.Count, Is.EqualTo(2));
	}

	[Test]
	public void ObserveOrAttach_ZipName_UsesFileNameOnly(){
		var table = new DownloadManager2JobTable();
		Assert.That(table.ObserveOrAttach("gen3d/a", @"folder\pack.zip", "A", "https://a"), Is.True);
		Assert.That(table.TryGet("gen3d/a", out var job), Is.True);
		Assert.That(job.zip_name, Is.EqualTo("pack.zip"));
	}
}
