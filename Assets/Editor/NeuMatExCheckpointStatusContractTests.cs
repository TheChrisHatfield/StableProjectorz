using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-45: panel checkpoint status. States are none, refused, or files present. Never an encode or 17+6 claim.
public sealed class NeuMatExCheckpointStatusContractTests {

	string root;
	byte[] payload;

	[SetUp]
	public void Setup() {
		NeuMatExCheckpointStatus.Reset();
		root = Path.Combine(Path.GetTempPath(), "neumatex-ckptstatus-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		payload = Encoding.ASCII.GetBytes("status-shard");
		File.WriteAllBytes(Path.Combine(root, "shard.bin"), payload);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExCheckpointStatus.Reset();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	void WriteGoodManifest() {
		var doc = new JObject {
			["schema"] = NeuMatExCheckpointProbe.Schema,
			["entries"] = new JArray { new JObject {
				["name"] = "shard.bin",
				["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(payload),
				["slot"] = NeuMatExCheckpointProbe.SlotWanDit,
				["family"] = NeuMatExCheckpointProbe.FamilyWan
			} }
		};
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName), doc.ToString());
	}

	[Test]
	public void Default_IsNoFolder() {
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
	}

	[Test]
	public void NullOrEmptyFolder_IsNoFile() {
		Assert.That(NeuMatExCheckpointStatus.Record(null), Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
		Assert.That(NeuMatExCheckpointStatus.Record(string.Empty), Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
	}

	[Test]
	public void NoManifest_IsRefused() {
		Assert.That(NeuMatExCheckpointStatus.Record(root), Does.StartWith("refused:"));
	}

	[Test]
	public void VerifiedFiles_ReportFilesPresent_NotEncode() {
		WriteGoodManifest();
		string s = NeuMatExCheckpointStatus.Record(root);
		Assert.That(s, Is.EqualTo(NeuMatExCheckpointStatus.FilesPresentNote));
		Assert.That(s, Does.Contain("no encode run"));
		Assert.That(s, Does.Contain("InferComplete false"));
	}

	[Test]
	public void Reset_ReturnsToNoFile() {
		WriteGoodManifest();
		NeuMatExCheckpointStatus.Record(root);
		NeuMatExCheckpointStatus.Reset();
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
	}

	[Test]
	public void Panel_StatusText_ShowsCheckpointLine() {
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		Assert.That(text, Does.Contain("checkpoint: " + NeuMatExCheckpointStatus.NoFile));
		Assert.That(text, Does.Contain("tracer worker: "));
	}

	[Test]
	public void States_NeverClaimEncodeOr17Plus6_OrForbiddenCaption() {
		WriteGoodManifest();
		string[] outputs = {
			NeuMatExCheckpointStatus.Record(null),
			NeuMatExCheckpointStatus.Record(root),
			NeuMatExCheckpointStatus.Record(Path.Combine(root, "missing"))
		};
		foreach (string s in outputs) {
			Assert.That(s, Does.Not.Contain("17+6"));
			Assert.That(s, Does.Not.Contain("encode ok"));
			Assert.That(s, Does.Not.Contain("InferComplete true"));
			Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(s), Is.False, s);
		}
	}

	// Loop 4 (b9): a state recorded for project A must not read as present for project B.
	[Test]
	public void Q_Loop4_StatusRecordedForOneProject_NotShownForAnother() {
		string spzA = Path.Combine(root, "A.spz");
		string spzB = Path.Combine(root, "B.spz");
		File.WriteAllText(spzA, "{}");
		WriteGoodManifest();
		try {
			NeuMatExProjectContext.SetLastSpz(spzA);
			NeuMatExCheckpointStatus.RecordResult(NeuMatExCheckpointProbe.Probe(root));
			Assert.That(NeuMatExCheckpointStatus.CurrentFor(spzA), Is.EqualTo(NeuMatExCheckpointStatus.FilesPresentNote));
			Assert.That(NeuMatExCheckpointStatus.CurrentFor(spzB), Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
			Assert.That(NeuMatExCheckpointStatus.CurrentFor(null), Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
			Assert.That(NeuMatExCheckpointStatus.CurrentFor(string.Empty), Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
		} finally {
			NeuMatExProjectContext.Clear();
		}
	}

	[Test]
	public void Source_Status_NeverSetsInferenceFlags() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointStatus.cs"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
	}
}
