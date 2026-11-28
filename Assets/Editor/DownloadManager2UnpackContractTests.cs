using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using spz;

/// <summary>docs/specs/download-manager-2: while unzipping, the dock must show real progress (count + file names), not only "Unpacking files…".</summary>
public sealed class DownloadManager2UnpackContractTests {

	static string MakeTempDir(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-unpack-" + Path.GetRandomFileName());
		Directory.CreateDirectory(root);
		return root;
	}

	[Test]
	public void Feed_EmptyBeforeAnyEntry(){
		var feed = new DownloadManager2UnpackFeed();
		Assert.That(feed.Snapshot(), Is.EqualTo(""));
	}

	[Test]
	public void Feed_ShowsCounterAndNewestNamesOnly(){
		var feed = new DownloadManager2UnpackFeed();
		feed.Begin(20);
		for(int i = 0; i < 10; i++){ feed.Entry("pack/file" + i + ".bin"); }
		string snap = feed.Snapshot();
		StringAssert.StartsWith("Unpacking 10 of 20 files", snap);
		Assert.That(snap, Does.Contain("file9.bin"));
		Assert.That(snap, Does.Contain("file4.bin"));
		Assert.That(snap, Does.Not.Contain("file3.bin"), "Only the newest MaxRecent names stay in the list.");
		Assert.That(feed.Done, Is.EqualTo(10));
		Assert.That(feed.Total, Is.EqualTo(20));
	}

	[Test]
	public void Feed_UnknownTotalSaysUnpackingFiles(){
		var feed = new DownloadManager2UnpackFeed();
		feed.Begin(0);
		feed.Entry("a.txt");
		StringAssert.StartsWith("Unpacking files", feed.Snapshot());
	}

	[Test]
	public void Feed_BeginResetsPreviousRun(){
		var feed = new DownloadManager2UnpackFeed();
		feed.Begin(3);
		feed.Entry("old.txt");
		feed.Begin(5);
		Assert.That(feed.Done, Is.EqualTo(0));
		Assert.That(feed.Snapshot(), Does.Not.Contain("old.txt"));
	}

	[Test]
	public void ExtractWithFeed_WritesFilesAndReportsEachOne(){
		string root = MakeTempDir();
		try {
			string zip = Path.Combine(root, "src.zip");
			string src = Path.Combine(root, "src");
			Directory.CreateDirectory(Path.Combine(src, "pack", "sub"));
			File.WriteAllText(Path.Combine(src, "pack", "run.bat"), "@echo off");
			File.WriteAllText(Path.Combine(src, "pack", "sub", "model.safetensors"), "x");
			File.WriteAllText(Path.Combine(src, "readme.txt"), "hi");
			ZipFile.CreateFromDirectory(src, zip);

			var feed = new DownloadManager2UnpackFeed();
			string dest = Path.Combine(root, "out");
			bool ok = DownloadManager2Unpack.ExtractWithFeed(zip, dest, feed, () => false);

			Assert.That(ok, Is.True);
			Assert.That(File.Exists(Path.Combine(dest, "pack", "run.bat")), Is.True);
			Assert.That(File.Exists(Path.Combine(dest, "pack", "sub", "model.safetensors")), Is.True);
			Assert.That(File.Exists(Path.Combine(dest, "readme.txt")), Is.True);
			Assert.That(feed.Done, Is.EqualTo(3), "Each written file is one feed entry; directory entries are not counted.");
			Assert.That(feed.Snapshot(), Does.Contain("pack/sub/model.safetensors").Or.Contain("readme.txt").Or.Contain("pack/run.bat"));
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ExtractWithFeed_TotalCountsFilesNotDirectories_AndReachesCompletion(){
		string root = MakeTempDir();
		try {
			string zip = Path.Combine(root, "dirs.zip");
			using(var archive = ZipFile.Open(zip, ZipArchiveMode.Create)){
				archive.CreateEntry("pack/");
				archive.CreateEntry("pack/empty/");
				using(var s = archive.CreateEntry("pack/a.txt").Open()){ s.WriteByte(1); }
				using(var s = archive.CreateEntry("pack/empty/b.txt").Open()){ s.WriteByte(2); }
			}
			var feed = new DownloadManager2UnpackFeed();
			Assert.That(DownloadManager2Unpack.ExtractWithFeed(zip, Path.Combine(root, "out"), feed, () => false), Is.True);
			Assert.That(feed.Total, Is.EqualTo(2), "Directory entries must not be counted in the total.");
			Assert.That(feed.Done, Is.EqualTo(feed.Total), "Progress must be able to reach the total.");
			StringAssert.StartsWith("Unpacking 2 of 2 files", feed.Snapshot());
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ExtractWithFeed_RejectsEntryEscapingDestination(){
		string root = MakeTempDir();
		try {
			string zip = Path.Combine(root, "evil.zip");
			using(var archive = ZipFile.Open(zip, ZipArchiveMode.Create)){
				using(var s = archive.CreateEntry("../escaped.txt").Open()){ s.WriteByte(1); }
			}
			string dest = Path.Combine(root, "out");
			Assert.That(() => DownloadManager2Unpack.ExtractWithFeed(zip, dest, new DownloadManager2UnpackFeed(), () => false),
				Throws.InstanceOf<InvalidDataException>());
			Assert.That(File.Exists(Path.Combine(root, "escaped.txt")), Is.False);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void Wiring_WorkerUsesFeedExtractor_AndDockShowsFeed(){
		// Integrated path: the real unzip worker and the real dock card must use the feed, not a stub.
		string hub = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(), "Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2.cs"));
		Assert.That(hub, Does.Contain("DownloadManager2Unpack.ExtractWithFeed("));
		Assert.That(hub, Does.Not.Contain("ZipFile.ExtractToDirectory(sourceZip"));
		Assert.That(hub, Does.Contain("job.unpackFeed = feedCopy;"));
		string dock = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(), "Assets", "_gm", "_Core", "IO", "Download", "DownloadManager2Dock_UI.cs"));
		Assert.That(dock, Does.Contain("job.unpackFeed.Snapshot()"));
		Assert.That(dock, Does.Contain("\"UnpackFiles\""));
	}

	static System.Collections.Generic.SortedDictionary<string, string> TreeHashes(string root){
		var map = new System.Collections.Generic.SortedDictionary<string, string>(System.StringComparer.Ordinal);
		using(var sha = System.Security.Cryptography.SHA256.Create()){
			foreach(var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)){
				string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
				using(var fs = File.OpenRead(f)){
					map[rel] = System.BitConverter.ToString(sha.ComputeHash(fs));
				}
			}
			foreach(var d in Directory.GetDirectories(root, "*", SearchOption.AllDirectories)){
				map[Path.GetRelativePath(root, d).Replace('\\', '/') + "/"] = "<dir>";
			}
		}
		return map;
	}

	static void BuildMixedTree(string src){
		Directory.CreateDirectory(Path.Combine(src, "deep", "a", "b", "c"));
		Directory.CreateDirectory(Path.Combine(src, "empty_dir"));
		File.WriteAllBytes(Path.Combine(src, "zero.bin"), new byte[0]);
		File.WriteAllText(Path.Combine(src, "deep", "a", "b", "c", "ünïcode 名前.txt"), "hello");
		var big = new byte[3 * 1024 * 1024];
		new System.Random(7).NextBytes(big);
		File.WriteAllBytes(Path.Combine(src, "deep", "big.safetensors"), big);
		for(int i = 0; i < 300; i++){
			string dir = Path.Combine(src, "many", "g" + (i % 7));
			Directory.CreateDirectory(dir);
			File.WriteAllText(Path.Combine(dir, "f" + i + ".json"), "{\"i\":" + i + "}");
		}
	}

	[Test]
	public void ExtractWithFeed_MatchesZipFileExtractToDirectory_ByEveryPathAndByte(){
		string root = MakeTempDir();
		try {
			string src = Path.Combine(root, "src");
			BuildMixedTree(src);
			string zip = Path.Combine(root, "mixed.zip");
			ZipFile.CreateFromDirectory(src, zip);

			string reference = Path.Combine(root, "ref");
			ZipFile.ExtractToDirectory(zip, reference, true);

			string mine = Path.Combine(root, "mine");
			var feed = new DownloadManager2UnpackFeed();
			Assert.That(DownloadManager2Unpack.ExtractWithFeed(zip, mine, feed, () => false), Is.True);

			var expected = TreeHashes(reference);
			var actual = TreeHashes(mine);
			Assert.That(actual.Count, Is.EqualTo(expected.Count), "same number of files and folders");
			foreach(var kv in expected){
				Assert.That(actual.ContainsKey(kv.Key), Is.True, "missing: " + kv.Key);
				Assert.That(actual[kv.Key], Is.EqualTo(kv.Value), "content differs: " + kv.Key);
			}
			int fileCount = 0;
			foreach(var kv in expected){ if(!kv.Key.EndsWith("/")){ fileCount++; } }
			Assert.That(feed.Total, Is.EqualTo(fileCount), "progress total equals real file count");
			Assert.That(feed.Done, Is.EqualTo(fileCount), "every file was reported");
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ExtractWithFeed_OverwritesExistingFiles(){
		string root = MakeTempDir();
		try {
			string src = Path.Combine(root, "src");
			Directory.CreateDirectory(src);
			File.WriteAllText(Path.Combine(src, "same.txt"), "new");
			string zip = Path.Combine(root, "o.zip");
			ZipFile.CreateFromDirectory(src, zip);
			string dest = Path.Combine(root, "out");
			Directory.CreateDirectory(dest);
			File.WriteAllText(Path.Combine(dest, "same.txt"), "old contents");
			Assert.That(DownloadManager2Unpack.ExtractWithFeed(zip, dest, null, () => false), Is.True);
			Assert.That(File.ReadAllText(Path.Combine(dest, "same.txt")), Is.EqualTo("new"));
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ExtractWithFeed_SplitArchive_JoinThenExtract_MatchesOriginal(){
		string root = MakeTempDir();
		try {
			string src = Path.Combine(root, "src");
			BuildMixedTree(src);
			string whole = Path.Combine(root, "whole.zip");
			ZipFile.CreateFromDirectory(src, whole);
			byte[] bytes = File.ReadAllBytes(whole);
			int third = bytes.Length / 3;
			File.WriteAllBytes(Path.Combine(root, "pack.zip.001"), bytes[..third]);
			File.WriteAllBytes(Path.Combine(root, "pack.zip.002"), bytes[third..(2 * third)]);
			File.WriteAllBytes(Path.Combine(root, "pack.zip.003"), bytes[(2 * third)..]);

			string[] parts = DownloadManager2Paths.FindSplitZipParts(root, "pack.zip.001");
			Assert.That(parts, Is.Not.Null);
			string joined = Path.Combine(root, "joined.zip");
			Assert.That(DownloadManager2Paths.JoinSplitZipParts(parts, joined), Is.True);

			string reference = Path.Combine(root, "ref");
			ZipFile.ExtractToDirectory(whole, reference, true);
			string mine = Path.Combine(root, "mine");
			var feed = new DownloadManager2UnpackFeed();
			Assert.That(DownloadManager2Unpack.ExtractWithFeed(joined, mine, feed, () => false), Is.True);
			Assert.That(TreeHashes(mine), Is.EqualTo(TreeHashes(reference)));
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void ExtractWithFeed_StopsWhenAbandoned(){
		string root = MakeTempDir();
		try {
			string zip = Path.Combine(root, "src.zip");
			string src = Path.Combine(root, "src");
			Directory.CreateDirectory(src);
			for(int i = 0; i < 5; i++){ File.WriteAllText(Path.Combine(src, "f" + i + ".txt"), "x"); }
			ZipFile.CreateFromDirectory(src, zip);

			var feed = new DownloadManager2UnpackFeed();
			int calls = 0;
			string dest = Path.Combine(root, "out");
			bool ok = DownloadManager2Unpack.ExtractWithFeed(zip, dest, feed, () => ++calls > 2);

			Assert.That(ok, Is.False, "Cancel/uninstall must abort the unzip, not finish it.");
			Assert.That(feed.Done, Is.LessThan(5));
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}
}
