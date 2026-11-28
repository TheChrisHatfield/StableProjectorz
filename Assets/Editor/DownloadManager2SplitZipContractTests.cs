using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using spz;

/// <summary>docs/specs/download-manager-2 R4.0: multi-file packages must join and unzip, not stall as "already extracted".</summary>
public sealed class DownloadManager2SplitZipContractTests {

	static string MakeTempDir(){
		string root = Path.Combine(Path.GetTempPath(), "dm2-split-" + Path.GetRandomFileName());
		Directory.CreateDirectory(root);
		return root;
	}

	static byte[] MakeZipBytes(string workDir){
		string zip = Path.Combine(workDir, "src.zip");
		using(var archive = ZipFile.Open(zip, ZipArchiveMode.Create)){
			var e = archive.CreateEntry("pack/run-fp16.bat");
			using(var s = e.Open()){
				var payload = new byte[64 * 1024];
				for(int i = 0; i < payload.Length; i++){ payload[i] = (byte)(i * 31); }
				s.Write(payload, 0, payload.Length);
			}
		}
		return File.ReadAllBytes(zip);
	}

	[Test]
	public void NumericSplit_FindJoinExtract_RoundTrips(){
		string root = MakeTempDir();
		try {
			byte[] whole = MakeZipBytes(root);
			int half = whole.Length / 2;
			File.WriteAllBytes(Path.Combine(root, "pack.zip.001"), whole[..half]);
			File.WriteAllBytes(Path.Combine(root, "pack.zip.002"), whole[half..]);

			string[] parts = DownloadManager2Paths.FindSplitZipParts(root, "pack.zip.001");
			Assert.That(parts, Is.Not.Null);
			Assert.That(parts.Length, Is.EqualTo(2));

			string joined = Path.Combine(root, "joined.zip");
			Assert.That(DownloadManager2Paths.JoinSplitZipParts(parts, joined), Is.True);
			Assert.That(File.ReadAllBytes(joined), Is.EqualTo(whole));

			string dest = Path.Combine(root, "out");
			Directory.CreateDirectory(dest);
			Assert.That(DownloadManager2Paths.ZipEntriesStayUnder(joined, dest), Is.True);
			ZipFile.ExtractToDirectory(joined, dest, true);
			Assert.That(File.Exists(Path.Combine(dest, "pack", "run-fp16.bat")), Is.True);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void SpannedZ01Split_FindsPartsWithZipLast(){
		string root = MakeTempDir();
		try {
			byte[] whole = MakeZipBytes(root);
			int half = whole.Length / 2;
			File.WriteAllBytes(Path.Combine(root, "pack.z01"), whole[..half]);
			File.WriteAllBytes(Path.Combine(root, "pack.zip"), whole[half..]);

			string[] parts = DownloadManager2Paths.FindSplitZipParts(root, "pack.zip");
			Assert.That(parts, Is.Not.Null);
			Assert.That(Path.GetFileName(parts[parts.Length - 1]), Is.EqualTo("pack.zip"));

			string joined = Path.Combine(root, "joined.zip");
			Assert.That(DownloadManager2Paths.JoinSplitZipParts(parts, joined), Is.True);
			Assert.That(File.ReadAllBytes(joined), Is.EqualTo(whole));
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void WholeZip_IsNotTreatedAsSplit(){
		string root = MakeTempDir();
		try {
			File.WriteAllBytes(Path.Combine(root, "pack.zip"), MakeZipBytes(root));
			Assert.That(DownloadManager2Paths.FindSplitZipParts(root, "pack.zip"), Is.Null);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void LandedFolderWithOnlyParts_IsNotExtracted(){
		string root = MakeTempDir();
		try {
			File.WriteAllBytes(Path.Combine(root, "pack.zip.001"), new byte[] { 1, 2 });
			File.WriteAllBytes(Path.Combine(root, "pack.zip.002"), new byte[] { 3, 4 });
			string[] items = Directory.GetFileSystemEntries(root);
			Assert.That(DownloadManager2Paths.IsOnlySplitArchiveLanded(root, "pack.zip.001", items), Is.True);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void LoneVolume_IsStillArchiveNotExtracted(){
		string root = MakeTempDir();
		try {
			File.WriteAllBytes(Path.Combine(root, "pack.zip.001"), new byte[] { 1, 2, 3 });
			string[] items = Directory.GetFileSystemEntries(root);
			Assert.That(DownloadManager2Paths.FindSplitZipParts(root, "pack.zip.001"), Is.Null);
			Assert.That(DownloadManager2Paths.IsOnlySplitArchiveLanded(root, "pack.zip.001", items), Is.True);
			Assert.That(DownloadManager2Paths.ZipLooksReadable(Path.Combine(root, "pack.zip.001")), Is.False);
			Assert.That(DownloadManager2Paths.IsSplitVolumeFileName("pack.zip.001"), Is.True);
			Assert.That(DownloadManager2Paths.IsSplitVolumeFileName("pack.zip"), Is.False);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void JoinTempName_DoesNotCountAsExtracted(){
		string root = MakeTempDir();
		try {
			File.WriteAllBytes(Path.Combine(root, "pack.zip.001"), new byte[] { 1, 2 });
			File.WriteAllBytes(Path.Combine(root, "pack.zip.002"), new byte[] { 3, 4 });
			File.WriteAllBytes(Path.Combine(root, "spz-joined-deadbeef.zip"), new byte[] { 5 });
			string[] items = Directory.GetFileSystemEntries(root);
			Assert.That(DownloadManager2Paths.IsOnlySplitArchiveLanded(root, "pack.zip.001", items), Is.True);
		} finally {
			try { Directory.Delete(root, true); } catch { }
		}
	}
}
