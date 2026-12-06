using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-47: extract and generate consult the checkpoint probe beside the last .spz.
// A missing manifest does not block here (the encode still fails closed on its own path). A refused manifest fails the job.
// Nothing here fetches, and nothing sets InferComplete or Success.
public sealed class NeuMatExCheckpointConsultContractTests {

	string root;
	string spz;
	byte[] payload;

	[SetUp]
	public void Setup() {
		NeuMatExCheckpointStatus.Reset();
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-consult-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "scene.spz");
		payload = Encoding.ASCII.GetBytes("consult-shard");
		File.WriteAllBytes(Path.Combine(root, "shard.bin"), payload);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExCheckpointStatus.Reset();
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	void WriteManifest(params JObject[] entries) {
		var arr = new JArray();
		foreach (JObject e in entries) arr.Add(e);
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName),
			new JObject { ["schema"] = NeuMatExCheckpointProbe.Schema, ["entries"] = arr }.ToString());
	}

	static JObject Entry(string name, string fp, string slot, string family) => new JObject {
		["name"] = name, ["fingerprint"] = fp, ["slot"] = slot, ["family"] = family
	};

	string Fp(byte[] b) => NeuMatExExtractRegistry.Fingerprint(b);

	[Test]
	public void NoProject_NothingToConsult_Passes() {
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(null, out string err), Is.True);
		Assert.That(err, Is.Empty);
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(string.Empty, out _), Is.True);
	}

	[Test]
	public void NoManifestBesideSpz_DoesNotBlock_AndLeavesStatusAlone() {
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(spz, out string err), Is.True, err);
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
	}

	[Test]
	public void MixedManifest_FailsTheJob() {
		byte[] lm = Encoding.ASCII.GetBytes("lmrm-consult");
		File.WriteAllBytes(Path.Combine(root, "lmrm.bin"), lm);
		WriteManifest(
			Entry("shard.bin", Fp(payload), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan),
			Entry("lmrm.bin", Fp(lm), NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyLmrm));
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(spz, out string err), Is.False);
		Assert.That(err, Does.StartWith("checkpoint probe refused:"));
		Assert.That(err, Does.Contain("LMRM mixed"));
		Assert.That(NeuMatExCheckpointStatus.Current, Does.StartWith("refused:"));
	}

	[Test]
	public void ValidManifest_PassesAndReportsFilesPresent_NotEncode() {
		WriteManifest(Entry("shard.bin", Fp(payload), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan));
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(spz, out string err), Is.True, err);
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.FilesPresentNote));
		Assert.That(NeuMatExCheckpointStatus.Current, Does.Contain("InferComplete false"));
	}

	[Test]
	public void HashMismatchBesideSpz_FailsTheJob() {
		WriteManifest(Entry("shard.bin", "sha256:" + new string('0', 64),
			NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan));
		Assert.That(NeuMatExCheckpointProbe.TryConsultForSpz(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("SHA-256 mismatch"));
	}

	[Test]
	public void JobApi_ExtractAndGenerate_BothConsultBeforeEncode() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		int calls = 0;
		int idx = 0;
		while ((idx = src.IndexOf("NeuMatExCheckpointProbe.TryConsultFor", idx, StringComparison.Ordinal)) >= 0) {
			calls++;
			idx += 1;
		}
		// extract, generate, tto, path_c (cmp-47/48) and own_basis_train (cmp-49) each consult once.
		Assert.That(calls, Is.EqualTo(5), "five consult call sites across the job kinds");
		Assert.That(src, Does.Contain("\"checkpoint\""), "refusal stage is named");
	}

	[Test]
	public void Source_Consult_NeverFetchesOrSetsFlags() {
		string probe = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointProbe.cs"));
		Assert.That(probe, Does.Not.Contain("http"));
		Assert.That(probe, Does.Not.Contain("InferComplete = true"));
		Assert.That(probe, Does.Not.Contain("Success = true"));
	}
}
