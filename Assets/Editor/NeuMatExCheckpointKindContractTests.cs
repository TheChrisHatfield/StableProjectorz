using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-46: checkpoint slot/family rules. Cosmos never stands in for Wan, Wan is never the generate model,
// and LMRM is never mixed with another family. A passing kind check is still not an encode and not a success.
public sealed class NeuMatExCheckpointKindContractTests {

	string root;
	byte[] payload;

	[SetUp]
	public void Setup() {
		root = Path.Combine(Path.GetTempPath(), "neumatex-kind-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		payload = Encoding.ASCII.GetBytes("kind-shard");
		File.WriteAllBytes(Path.Combine(root, "shard.bin"), payload);
	}

	[TearDown]
	public void Teardown() {
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject Entry(string name, string fp, string slot, string family) => new JObject {
		["name"] = name, ["fingerprint"] = fp, ["slot"] = slot, ["family"] = family
	};

	void WriteManifest(params JObject[] entries) {
		var arr = new JArray();
		foreach (JObject e in entries) arr.Add(e);
		var doc = new JObject { ["schema"] = NeuMatExCheckpointProbe.Schema, ["entries"] = arr };
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName), doc.ToString());
	}

	string Fp() => NeuMatExExtractRegistry.Fingerprint(payload);

	[Test]
	public void CosmosInWanSlot_IsRefused() {
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyCosmos));
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Cosmos-as-Wan refused"));
	}

	[Test]
	public void WanInGenerateSlot_IsRefused() {
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotGenerate, NeuMatExCheckpointProbe.FamilyWan));
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Wan-as-generate refused"));
	}

	[Test]
	public void LmrmMixedWithWan_IsRefused() {
		File.WriteAllBytes(Path.Combine(root, "lmrm.bin"), Encoding.ASCII.GetBytes("lmrm-shard"));
		string lmrmFp = NeuMatExExtractRegistry.Fingerprint(Encoding.ASCII.GetBytes("lmrm-shard"));
		WriteManifest(
			Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan),
			Entry("lmrm.bin", lmrmFp, NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyLmrm));
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("LMRM mixed"));
	}

	[Test]
	public void LmrmFamilyInWanSlot_IsRefused() {
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyLmrm));
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void UnknownSlotOrFamily_IsRefused() {
		WriteManifest(Entry("shard.bin", Fp(), "mystery_slot", NeuMatExCheckpointProbe.FamilyWan));
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotWanDit, "llama"));
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void MissingSlotOrFamily_IsRefused() {
		var noSlot = new JObject { ["name"] = "shard.bin", ["fingerprint"] = Fp(), ["family"] = "wan" };
		WriteManifest(noSlot);
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.False);
	}

	[Test]
	public void WanInWanSlot_Passes_ButIsNotAnEncode() {
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan));
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(NeuMatExCheckpointProbe.NoEncodeNote, Does.Contain("no encode run"));
	}

	[Test]
	public void CosmosInGenerateSlot_Passes() {
		WriteManifest(Entry("shard.bin", Fp(), NeuMatExCheckpointProbe.SlotGenerate, NeuMatExCheckpointProbe.FamilyCosmos));
		Assert.That(NeuMatExCheckpointProbe.Probe(root).Ok, Is.True);
	}

	[Test]
	public void CheckKind_TableMatchesRules() {
		Assert.That(NeuMatExCheckpointProbe.CheckKind("wan_vae", "wan"), Is.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind("lmrm", "lmrm"), Is.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind("lmrm", "wan"), Is.Not.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind("wan_dit", "cosmos"), Is.Not.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind("generate", "wan"), Is.Not.Null);
	}

	[Test]
	public void Source_KindRules_NoRemoteSlugsOrFlags() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointProbe.cs"));
		Assert.That(src, Does.Not.Contain("huggingface"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
	}
}
