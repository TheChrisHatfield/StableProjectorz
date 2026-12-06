using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53 (P1 worker-extract): acceptance is fail-closed. Outputs register only when every hash verifies.
// The host never runs a DiT, never sets InferComplete or Success, and never accepts a worker claim of either.
public sealed class NeuMatExWorkerExtractContractTests {

	string root;
	byte[] outA;
	byte[] outB;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		root = Path.Combine(Path.GetTempPath(), "neumatex-worker-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		outA = Encoding.ASCII.GetBytes("worker-output-a");
		outB = Encoding.ASCII.GetBytes("worker-output-b");
		File.WriteAllBytes(Path.Combine(root, "a.bin"), outA);
		File.WriteAllBytes(Path.Combine(root, "b.bin"), outB);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExExtractRegistry.ClearAll();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static string Decoder => "sha256:" + new string('d', 64);

	JObject Good() => new JObject {
		["schema"] = NeuMatExWorkerExtract.Schema,
		["worker_kind"] = NeuMatExWorkerExtract.KindCuda,
		["profile"] = NeuMatExWorkerExtract.ProfileMvp,
		["view_count"] = NeuMatExWorkerExtract.ViewCount,
		["decoder_id"] = Decoder,
		["outputs"] = new JArray {
			new JObject { ["name"] = "a.bin", ["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(outA) }
		}
	};

	static NeuMatExWorkerExtractResult Accept(JObject d, string folder) => NeuMatExWorkerExtract.Accept(d.ToString(), folder);

	[Test]
	public void ValidManifest_VerifiesAndRegistersFingerprint() {
		NeuMatExWorkerExtractResult r = Accept(Good(), root);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Fingerprints.Count, Is.EqualTo(1));
		Assert.That(NeuMatExExtractRegistry.IsRegistered(NeuMatExExtractRegistry.Fingerprint(outA)), Is.True);
	}

	[Test]
	public void HostSelfAndUnityHdrp_AreRefused() {
		JObject h = Good();
		h["worker_kind"] = NeuMatExWorkerExtract.KindHostSelf;
		Assert.That(Accept(h, root).Error, Does.Contain("host_csharp_self"));
		JObject u = Good();
		u["worker_kind"] = NeuMatExWorkerExtract.KindUnityHdrp;
		Assert.That(Accept(u, root).Error, Does.Contain("unity_hdrp"));
		Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0));
	}

	[Test]
	public void WrongSchemaOrKind_IsRefused() {
		JObject s = Good();
		s["schema"] = "other";
		Assert.That(Accept(s, root).Ok, Is.False);
		JObject k = Good();
		k["worker_kind"] = "llama_worker";
		Assert.That(Accept(k, root).Ok, Is.False);
	}

	[Test]
	public void WorkerClaimsOfInferenceOrSuccess_AreRefused() {
		JObject i = Good();
		i["inference_complete"] = true;
		Assert.That(Accept(i, root).Error, Does.Contain("host forces InferComplete false"));
		JObject s = Good();
		s["success_claimed"] = true;
		Assert.That(Accept(s, root).Ok, Is.False);
		JObject nb = Good();
		nb["success_claimed"] = "yes";
		Assert.That(Accept(nb, root).Ok, Is.False, "non-boolean claim refused, not thrown");
	}

	[Test]
	public void PaperProfileOrWrongViewCount_IsRefused() {
		JObject p = Good();
		p["profile"] = "paper";
		Assert.That(Accept(p, root).Error, Does.Contain("mvp only"));
		JObject v = Good();
		v["view_count"] = 17;
		Assert.That(Accept(v, root).Error, Does.Contain("view_count must be 6"));
	}

	[Test]
	public void BadDecoderOrFingerprint_IsRefused() {
		JObject d = Good();
		d["decoder_id"] = "abc";
		Assert.That(Accept(d, root).Ok, Is.False);
		JObject f = Good();
		((JArray)f["outputs"])[0]["fingerprint"] = "0123";
		Assert.That(Accept(f, root).Ok, Is.False);
	}

	[Test]
	public void EmptyOutputs_AreRefused() {
		JObject d = Good();
		d["outputs"] = new JArray();
		Assert.That(Accept(d, root).Ok, Is.False);
	}

	[Test]
	public void PathTraversalAndDuplicates_AreRefused() {
		JObject t = Good();
		((JArray)t["outputs"])[0]["name"] = "../a.bin";
		Assert.That(Accept(t, root).Ok, Is.False);
		JObject dup = Good();
		((JArray)dup["outputs"]).Add(new JObject { ["name"] = "a.bin", ["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(outA) });
		Assert.That(Accept(dup, root).Error, Does.Contain("duplicate"));
	}

	[Test]
	public void MissingFile_IsRefused() {
		JObject m = Good();
		((JArray)m["outputs"])[0]["name"] = "absent.bin";
		Assert.That(Accept(m, root).Error, Does.Contain("file missing"));
	}

	[Test]
	public void HashMismatch_RegistersNothing_EvenForGoodSibling() {
		JObject d = Good();
		((JArray)d["outputs"]).Add(new JObject {
			["name"] = "b.bin",
			["fingerprint"] = "sha256:" + new string('0', 64)
		});
		NeuMatExWorkerExtractResult r = Accept(d, root);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("nothing registered"));
		Assert.That(NeuMatExExtractRegistry.IsRegistered(NeuMatExExtractRegistry.Fingerprint(outA)), Is.False,
			"a good sibling must not register when another output fails");
	}

	[Test]
	public void MissingFolder_IsRefused() {
		Assert.That(Accept(Good(), Path.Combine(root, "nope")).Ok, Is.False);
		Assert.That(NeuMatExWorkerExtract.Accept(Good().ToString(), null).Ok, Is.False);
	}

	[Test]
	public void Source_WorkerExtract_NeverSetsInferenceOrSuccess_OrRunsDit() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExWorkerExtract.cs"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
		Assert.That(src, Does.Not.Contain("CreateTable5"));
		Assert.That(src, Does.Not.Contain("huggingface"));
	}
}
