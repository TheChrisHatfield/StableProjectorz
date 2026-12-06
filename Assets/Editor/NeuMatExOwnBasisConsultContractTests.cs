using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-49: own_basis_train consults the checkpoint probe beside the last .spz.
// wan and cosmos families and the generate slot are refused on this kind. Missing manifest means no consult.
// Nothing here fetches, and nothing sets InferComplete or Success.
public sealed class NeuMatExOwnBasisConsultContractTests {

	string root;
	string spz;
	byte[] payload;

	[SetUp]
	public void Setup() {
		NeuMatExCheckpointStatus.Reset();
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-ownbasis-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "scene.spz");
		payload = Encoding.ASCII.GetBytes("ownbasis-shard");
		File.WriteAllBytes(Path.Combine(root, "shard.bin"), payload);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExCheckpointStatus.Reset();
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	string Fp() => NeuMatExExtractRegistry.Fingerprint(payload);

	void WriteOne(string slot, string family) {
		var entry = new JObject { ["name"] = "shard.bin", ["fingerprint"] = Fp(), ["slot"] = slot, ["family"] = family };
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName),
			new JObject { ["schema"] = NeuMatExCheckpointProbe.Schema, ["entries"] = new JArray { entry } }.ToString());
	}

	[Test]
	public void NoManifestBesideSpz_NoConsult_Passes() {
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out string err), Is.True, err);
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.NoFile));
	}

	[Test]
	public void NoProject_NoConsult_Passes() {
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(null, out _), Is.True);
	}

	[Test]
	public void WanFamily_IsRefused() {
		WriteOne(NeuMatExCheckpointProbe.SlotWanDit, NeuMatExCheckpointProbe.FamilyWan);
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("refuses wan and cosmos"));
	}

	[Test]
	public void CosmosFamily_IsRefused() {
		WriteOne(NeuMatExCheckpointProbe.SlotGenerate, NeuMatExCheckpointProbe.FamilyCosmos);
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("refuses wan and cosmos"));
	}

	[Test]
	public void GenerateSlot_IsRefused_EvenForLmrm() {
		WriteOne(NeuMatExCheckpointProbe.SlotGenerate, NeuMatExCheckpointProbe.FamilyLmrm);
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out _), Is.False);
	}

	[Test]
	public void LmrmInLmrmSlot_Passes_ButIsNotTraining() {
		WriteOne(NeuMatExCheckpointProbe.SlotLmrm, NeuMatExCheckpointProbe.FamilyLmrm);
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out string err), Is.True, err);
		Assert.That(NeuMatExCheckpointStatus.Current, Is.EqualTo(NeuMatExCheckpointStatus.FilesPresentNote));
	}

	[Test]
	public void HashMismatch_IsRefused() {
		var entry = new JObject { ["name"] = "shard.bin", ["fingerprint"] = "sha256:" + new string('0', 64),
			["slot"] = NeuMatExCheckpointProbe.SlotLmrm, ["family"] = NeuMatExCheckpointProbe.FamilyLmrm };
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName),
			new JObject { ["schema"] = NeuMatExCheckpointProbe.Schema, ["entries"] = new JArray { entry } }.ToString());
		Assert.That(NeuMatExCheckpointProbe.TryConsultForOwnBasis(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("SHA-256 mismatch"));
	}

	[Test]
	public void JobApi_OwnBasisBranch_ConsultsBeforeScaffold() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("TryConsultForOwnBasis(NeuMatExProjectContext.LastSpzPath"));
		Assert.That(src, Does.Contain("KindOwnBasisTrain, StringComparison.Ordinal) && !NeuMatExCheckpointProbe.TryConsultForOwnBasis"));
	}

	[Test]
	public void Source_OwnBasisConsult_NeverFetchesOrSetsFlags() {
		string probe = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExCheckpointProbe.cs"));
		Assert.That(probe, Does.Not.Contain("http"));
		Assert.That(probe, Does.Not.Contain("InferComplete = true"));
		Assert.That(probe, Does.Not.Contain("Success = true"));
	}
}
