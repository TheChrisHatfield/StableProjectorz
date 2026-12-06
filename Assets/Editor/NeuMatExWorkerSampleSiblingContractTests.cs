using System;
using System.IO;
using NUnit.Framework;
using spz.NeuMatEx;

public sealed class NeuMatExWorkerSampleSiblingContractTests {
	string _root;

	[SetUp]
	public void SetUp() {
		_root = Path.Combine(Path.GetTempPath(), "neumatex_ws_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_root);
		NeuMatExWorkerSampleStatus.Reset();
		NeuMatExWorkerSampleStatus.BoundHost = null;
	}

	[TearDown]
	public void TearDown() {
		NeuMatExWorkerSampleStatus.Reset();
		NeuMatExWorkerSampleStatus.BoundHost = null;
		try { Directory.Delete(_root, true); } catch { }
	}

	[Test]
	public void NoSpz_ReportsNoFile() {
		Assert.That(NeuMatExWorkerSampleStatus.RefreshFromSibling(null), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
		Assert.That(NeuMatExWorkerSampleStatus.RefreshFromSibling(""), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void SpzWithoutSiblingFile_ReportsNoFile() {
		string spz = Path.Combine(_root, "proj.spz");
		Assert.That(NeuMatExWorkerSampleStatus.RefreshFromSibling(spz), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void SiblingFileWithoutHostDecoder_FailsClosed() {
		string spz = Path.Combine(_root, "proj.spz");
		Directory.CreateDirectory(Path.Combine(_root, "NeuMatEx"));
		File.WriteAllText(Path.Combine(_root, "NeuMatEx", "worker_samples.json"), "{}");
		string s = NeuMatExWorkerSampleStatus.RefreshFromSibling(spz);
		Assert.That(s.StartsWith("refused:"), Is.True, s);
		Assert.That(s, Does.Not.Contain("matched"));
	}

	[Test]
	public void SiblingFileInvalid_RefusesWithoutMatch() {
		string spz = Path.Combine(_root, "proj.spz");
		Directory.CreateDirectory(Path.Combine(_root, "NeuMatEx"));
		File.WriteAllText(Path.Combine(_root, "NeuMatEx", "worker_samples.json"), "not json");
		string s = NeuMatExWorkerSampleStatus.RefreshFromSibling(spz);
		Assert.That(s.StartsWith("refused:"), Is.True, s);
		Assert.That(NeuMatExWorkerSampleStatus.Current, Is.EqualTo(s));
	}

	[Test]
	public void Refresh_RemovedFile_ReturnsToNoFile() {
		string spz = Path.Combine(_root, "proj.spz");
		Directory.CreateDirectory(Path.Combine(_root, "NeuMatEx"));
		string file = Path.Combine(_root, "NeuMatEx", "worker_samples.json");
		File.WriteAllText(file, "{}");
		Assert.That(NeuMatExWorkerSampleStatus.RefreshFromSibling(spz).StartsWith("refused:"), Is.True);
		File.Delete(file);
		Assert.That(NeuMatExWorkerSampleStatus.RefreshFromSibling(spz), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void Source_Status_NeverClaimsMatch() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "_gm/Features/NeuMatEx/NeuMatExWorkerSampleStatus.cs"));
		Assert.That(src.Contains("Matched = true"), Is.False);
		Assert.That(src.Contains("InferComplete = true"), Is.False);
	}
}
