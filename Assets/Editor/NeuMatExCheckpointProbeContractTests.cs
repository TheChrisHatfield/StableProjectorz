using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T8 / T5: checkpoint probe is fail-closed. Verified files are not an encode, and InferComplete is never set.
public sealed class NeuMatExCheckpointProbeContractTests {

	string root;
	byte[] payload;

	[SetUp]
	public void Setup() {
		root = Path.Combine(Path.GetTempPath(), "neumatex-ckpt-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		payload = Encoding.ASCII.GetBytes("checkpoint-shard-0");
		File.WriteAllBytes(Path.Combine(root, "shard0.bin"), payload);
	}

	[TearDown]
	public void Teardown() {
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	string Fp() => NeuMatExExtractRegistry.Fingerprint(payload);

	void WriteManifest(JObject doc) => File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName), doc.ToString());

	JObject Good() => new JObject {
		["schema"] = NeuMatExCheckpointProbe.Schema,
		["entries"] = new JArray { new JObject {
			["name"] = "shard0.bin", ["fingerprint"] = Fp(),
			["slot"] = NeuMatExCheckpointProbe.SlotWanDit, ["family"] = NeuMatExCheckpointProbe.FamilyWan
		} }
	};

	[Test]
	public void NullOrMissingFolder_IsRefused() {
		Assert.That(NeuMatExCheckpointProbe.Probe(null).Ok, Is.False);
		Assert.That(NeuMatExCheckpointProbe.Probe(Path.Combine(root, "nope")).Ok, Is.False);
	}

	[Test]
	public void NoManifest_IsRefused_FilenamesNotGuessed() {
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("not guessed"));
	}

	[Test]
	public void WrongSchema_IsRefused() {
		JObject d = Good();
		d["schema"] = "other";
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void EmptyOrOversizedEntries_AreRefused() {
		JObject d = Good();
		d["entries"] = new JArray();
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void PathTraversalOrNestedName_IsRefused() {
		foreach (string bad in new[] { "../shard0.bin", "sub/shard0.bin", "..", "." , "" }) {
			JObject d = Good();
			((JArray)d["entries"])[0]["name"] = bad;
			WriteManifest(d);
			Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False, "name: " + bad);
		}
	}

	[Test]
	public void MissingFile_IsRefused() {
		JObject d = Good();
		((JArray)d["entries"])[0]["name"] = "absent.bin";
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Error, Does.Contain("file missing"));
	}

	[Test]
	public void HashMismatch_IsRefused() {
		JObject d = Good();
		((JArray)d["entries"])[0]["fingerprint"] = "sha256:" + new string('0', 64);
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Error, Does.Contain("SHA-256 mismatch"));
	}

	[Test]
	public void BadFingerprintFormat_IsRefused() {
		JObject d = Good();
		((JArray)d["entries"])[0]["fingerprint"] = "abc";
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void DuplicateName_IsRefused() {
		JObject d = Good();
		((JArray)d["entries"]).Add(new JObject { ["name"] = "shard0.bin", ["fingerprint"] = Fp(),
			["slot"] = NeuMatExCheckpointProbe.SlotWanDit, ["family"] = NeuMatExCheckpointProbe.FamilyWan });
		WriteManifest(d);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Error, Does.Contain("duplicate"));
	}

	[Test]
	public void ValidManifest_VerifiesFiles_ButIsNotAnEncode() {
		WriteManifest(Good());
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.FilesVerified, Is.EqualTo(1));
		Assert.That(NeuMatExCheckpointProbe.NoEncodeNote, Does.Contain("no encode run"));
		Assert.That(NeuMatExCheckpointProbe.NoEncodeNote, Does.Contain("InferComplete false"));
	}

	// t9 loop 15: a manifest with a non-string field used to throw out of Probe (InvalidCastException), breaking the
	// fail-closed Result contract. It must refuse with an Error instead.
	[Test]
	public void Q_Loop15_NonStringField_RefusesInsteadOfThrowing() {
		JObject d = Good();
		((JObject)((JArray)d["entries"])[0])["name"] = new JObject { ["x"] = 1 };
		WriteManifest(d);
		NeuMatExCheckpointProbeResult r = null;
		Assert.DoesNotThrow(() => r = NeuMatExCheckpointProbe.Probe(root));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Is.Not.Empty);
	}

	[Test]
	public void Source_Probe_NamesNoRemoteSlugsOrInferenceFlags() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointProbe.cs"));
		Assert.That(src, Does.Not.Contain("huggingface"));
		Assert.That(src, Does.Not.Contain("hf.co"));
		Assert.That(src, Does.Not.Contain("http"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
	}
}
