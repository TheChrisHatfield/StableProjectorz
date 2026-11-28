using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// TRELLIS.2 model cache kept across uninstall: stash moves code\models out of the pack, restore moves it back,
/// and neither step deletes data it did not move.
/// </summary>
public sealed class DownloadManager2ModelCacheContractTests {

	string _root;

	[SetUp]
	public void SetUp() {
		_root = Path.Combine(Path.GetTempPath(), "spz-mc-" + System.Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_root);
	}

	[TearDown]
	public void TearDown() {
		try { if (Directory.Exists(_root)) { Directory.Delete(_root, true); } } catch { }
	}

	string MakePack(string packName) {
		string pack = Path.Combine(_root, "app", "gen3d", packName);
		Directory.CreateDirectory(Path.Combine(pack, "code"));
		File.WriteAllText(Path.Combine(pack, "code", "install.py"), "x");
		return pack;
	}

	[Test]
	public void Stash_MovesModelsOutOfPack_AndRestoreBringsThemBack() {
		string pack = MakePack("trellis2-spz");
		string models = DownloadManager2ModelCache.ModelsDir(pack);
		Directory.CreateDirectory(Path.Combine(models, "hub"));
		File.WriteAllText(Path.Combine(models, "hub", "weights.safetensors"), "weights");
		string app = Path.Combine(_root, "app");

		Assert.That(DownloadManager2ModelCache.Stash(pack, app, "trellis2-spz", out _), Is.True);
		Assert.That(Directory.Exists(models), Is.False, "cache must leave the pack");
		Assert.That(File.Exists(Path.Combine(DownloadManager2ModelCache.StashDir(app, "trellis2-spz"), "hub", "weights.safetensors")), Is.True);

		// Pack is deleted and unzipped again: a fresh code folder with no models.
		Directory.Delete(pack, true);
		Directory.CreateDirectory(Path.Combine(pack, "code"));
		Assert.That(DownloadManager2ModelCache.Restore(pack, app, "trellis2-spz", out _), Is.True);
		Assert.That(File.Exists(Path.Combine(models, "hub", "weights.safetensors")), Is.True, "weights must be back in place");
		Assert.That(Directory.Exists(DownloadManager2ModelCache.StashDir(app, "trellis2-spz")), Is.False, "stash must be consumed");
	}

	[Test]
	public void Stash_NoModelsFolder_ReturnsFalseAndTouchesNothing() {
		string pack = MakePack("trellis2-spz");
		string app = Path.Combine(_root, "app");
		Assert.That(DownloadManager2ModelCache.Stash(pack, app, "trellis2-spz", out string note), Is.False);
		Assert.That(note, Does.Contain("none"));
		Assert.That(File.Exists(Path.Combine(pack, "code", "install.py")), Is.True);
	}

	[Test]
	public void Stash_EarlierStashExists_KeepsItAndDoesNotDelete() {
		string app = Path.Combine(_root, "app");
		string old = DownloadManager2ModelCache.StashDir(app, "trellis2-spz");
		Directory.CreateDirectory(old);
		File.WriteAllText(Path.Combine(old, "old.txt"), "keep me");
		string pack = MakePack("trellis2-spz");
		Directory.CreateDirectory(DownloadManager2ModelCache.ModelsDir(pack));

		Assert.That(DownloadManager2ModelCache.Stash(pack, app, "trellis2-spz", out _), Is.False);
		Assert.That(File.Exists(Path.Combine(old, "old.txt")), Is.True, "earlier stash must survive");
		Assert.That(Directory.Exists(DownloadManager2ModelCache.ModelsDir(pack)), Is.True, "new cache stays in pack");
	}

	[Test]
	public void Restore_PackAlreadyHasModels_KeepsNewAndLeavesStash() {
		string app = Path.Combine(_root, "app");
		string stash = DownloadManager2ModelCache.StashDir(app, "trellis2-spz");
		Directory.CreateDirectory(stash);
		File.WriteAllText(Path.Combine(stash, "stash.txt"), "s");
		string pack = MakePack("trellis2-spz");
		Directory.CreateDirectory(DownloadManager2ModelCache.ModelsDir(pack));

		Assert.That(DownloadManager2ModelCache.Restore(pack, app, "trellis2-spz", out _), Is.False);
		Assert.That(File.Exists(Path.Combine(stash, "stash.txt")), Is.True, "stash must stay when pack already has models");
	}

	[Test]
	public void Restore_NoStash_ReturnsFalse() {
		string pack = MakePack("trellis2-spz");
		Assert.That(DownloadManager2ModelCache.Restore(pack, Path.Combine(_root, "app"), "trellis2-spz", out _), Is.False);
	}

	[Test]
	public void Stash_IsPerPackFolder_NotShared() {
		string app = Path.Combine(_root, "app");
		string packA = MakePack("trellis2-spz");
		Directory.CreateDirectory(DownloadManager2ModelCache.ModelsDir(packA));
		Assert.That(DownloadManager2ModelCache.Stash(packA, app, "trellis2-spz", out _), Is.True);
		string other = MakePack("other-pack");
		Assert.That(DownloadManager2ModelCache.Restore(other, app, "other-pack", out _), Is.False,
			"another pack must not pick up trellis2's cache");
	}
}
