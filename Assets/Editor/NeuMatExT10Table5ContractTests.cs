using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53: t10_table5 slot and family rules; generate refuses t10 until a table5 loader is wired.
// There is no CreateTable5 stand-in and no bind. Nothing here sets Success or InferComplete.
public sealed class NeuMatExT10Table5ContractTests {

	string root;
	string spz;
	byte[] t10Bytes;
	byte[] lmrmBytes;

	[SetUp]
	public void Setup() {
		NeuMatExCheckpointStatus.Reset();
		root = Path.Combine(Path.GetTempPath(), "neumatex-t10-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "scene.spz");
		t10Bytes = Encoding.ASCII.GetBytes("t10-table5-weights");
		lmrmBytes = Encoding.ASCII.GetBytes("lmrm-weights");
		File.WriteAllBytes(Path.Combine(root, "t10.bin"), t10Bytes);
		File.WriteAllBytes(Path.Combine(root, "lmrm.bin"), lmrmBytes);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExCheckpointStatus.Reset();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject Entry(string name, byte[] bytes, string slot, string family) => new JObject {
		["name"] = name,
		["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(bytes),
		["slot"] = slot,
		["family"] = family
	};

	void WriteManifest(params JObject[] entries) {
		var arr = new JArray();
		foreach (JObject e in entries) arr.Add(e);
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName),
			new JObject { ["schema"] = NeuMatExCheckpointProbe.Schema, ["entries"] = arr }.ToString());
	}

	[Test]
	public void CheckKind_T10Table5Pair_Allowed_OtherPairsRefused() {
		Assert.That(NeuMatExCheckpointProbe.CheckKind(NeuMatExCheckpointProbe.SlotT10Table5, NeuMatExCheckpointProbe.FamilyTable5), Is.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind(NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyTable5), Is.Not.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind(NeuMatExCheckpointProbe.SlotGenerate, NeuMatExCheckpointProbe.FamilyTable5), Is.Not.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind(NeuMatExCheckpointProbe.SlotT10Table5, NeuMatExCheckpointProbe.FamilyWan), Is.Not.Null);
		Assert.That(NeuMatExCheckpointProbe.CheckKind(NeuMatExCheckpointProbe.SlotT10Table5, NeuMatExCheckpointProbe.FamilyLmrm), Is.Not.Null);
	}

	[Test]
	public void Table5MixedWithLmrm_IsRefused() {
		WriteManifest(
			Entry("t10.bin", t10Bytes, NeuMatExCheckpointProbe.SlotT10Table5, NeuMatExCheckpointProbe.FamilyTable5),
			Entry("lmrm.bin", lmrmBytes, NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyLmrm));
		NeuMatExCheckpointProbeResult r = NeuMatExCheckpointProbe.Probe(root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("mixed"), "the LMRM or table5 mix rule refuses the pair");
	}

	[Test]
	public void GenerateConsult_T10Entry_RefusedAsLoaderNotWired() {
		WriteManifest(Entry("t10.bin", t10Bytes, NeuMatExCheckpointProbe.SlotT10Table5, NeuMatExCheckpointProbe.FamilyTable5));
		Assert.That(NeuMatExCheckpointProbe.TryConsultForGenerate(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("t10 loader not wired"));
		Assert.That(err, Does.Contain("no t10_table5_sidecar.json"));
	}

	[Test]
	public void GenerateConsult_NoManifest_DoesNotBlockHere() {
		Assert.That(NeuMatExCheckpointProbe.TryConsultForGenerate(spz, out string err), Is.True, err);
	}

	[Test]
	public void GenerateConsult_LmrmOnly_PassesThisGate_ButGenerateStillFailsClosedInRun() {
		WriteManifest(Entry("lmrm.bin", lmrmBytes, NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyLmrm));
		Assert.That(NeuMatExCheckpointProbe.TryConsultForGenerate(spz, out string err), Is.True, err);
	}

	[Test]
	public void Source_Probe_HasNoCreateTable5StandIn_NoRemoteOrFlags() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointProbe.cs"));
		Assert.That(src, Does.Not.Contain("CreateTable5"));
		Assert.That(src, Does.Not.Contain("huggingface"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
	}

	[Test]
	public void JobApi_GenerateUsesTheGenerateGate() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExCheckpointProbe.TryConsultForGenerate(NeuMatExProjectContext.LastSpzPath"));
	}
}
