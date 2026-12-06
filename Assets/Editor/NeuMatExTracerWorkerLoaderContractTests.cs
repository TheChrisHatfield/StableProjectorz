using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T6 / R6 / R40: the tracer-worker loader is fail-closed. A valid manifest is a valid shape only.
// It never claims TTO success, never claims the 128 spp / 1000-step preset was met, and never accepts fake G-buffers.
public sealed class NeuMatExTracerWorkerLoaderContractTests {

	static readonly string Decoder = "sha256:" + new string('b', 64);
	static readonly string Lmrm = "sha256:" + new string('c', 64);
	static string registeredGb;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		registeredGb = NeuMatExExtractRegistry.Fingerprint(Encoding.ASCII.GetBytes("extract-output-1"));
		NeuMatExExtractRegistry.Register(registeredGb);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExExtractRegistry.ClearAll();
	}

	static JObject Doc() => new JObject {
		["schema"] = NeuMatExTracerWorkerLoader.Schema,
		["worker_kind"] = NeuMatExTracerWorkerLoader.WorkerKind,
		["decoder_id"] = Decoder,
		["lmrm_fingerprint"] = Lmrm,
		["spp"] = 16,
		["steps"] = 50,
		["gbuffer_fingerprints"] = new JArray { registeredGb }
	};

	static NeuMatExTracerWorkerLoadResult LoadDoc(JObject d) => NeuMatExTracerWorkerLoader.Load(d.ToString());

	[Test]
	public void WellFormedManifest_LoadsShapeOnly() {
		NeuMatExTracerWorkerLoadResult r = LoadDoc(Doc());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Set.DecoderId, Is.EqualTo(Decoder));
		Assert.That(r.Set.LmrmFingerprint, Is.EqualTo(Lmrm));
		Assert.That(r.Set.Spp, Is.EqualTo(16));
		Assert.That(r.Set.Steps, Is.EqualTo(50));
		Assert.That(r.Set.NamesPaperPreset, Is.False);
	}

	[Test]
	public void PaperNumbers_AreLabelOnly_NotSuccess() {
		JObject d = Doc();
		d["spp"] = 128;
		d["steps"] = 1000;
		NeuMatExTracerWorkerLoadResult r = LoadDoc(d);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Set.NamesPaperPreset, Is.True, "label only; the host still decides success");
	}

	[Test]
	public void SuccessClaimTrue_IsRefused() {
		JObject d = Doc();
		d["success_claimed"] = true;
		Assert.That(LoadDoc(d).Ok, Is.False);
	}

	[Test]
	public void SuccessClaimNonBoolean_IsRefusedNotThrown() {
		JObject d = Doc();
		d["success_claimed"] = "true";
		Assert.That(LoadDoc(d).Ok, Is.False);
	}

	[Test]
	public void SuccessClaimFalse_IsAccepted() {
		JObject d = Doc();
		d["success_claimed"] = false;
		Assert.That(LoadDoc(d).Ok, Is.True);
	}

	[Test]
	public void BitIdentityClaim_IsRefused() {
		JObject d = Doc();
		d["bit_identity_claimed"] = true;
		Assert.That(LoadDoc(d).Ok, Is.False);
	}

	[Test]
	public void HostAndHdrpKinds_AreRefused() {
		JObject host = Doc();
		host["worker_kind"] = NeuMatExTracerWorkerLoader.KindHostSelf;
		Assert.That(LoadDoc(host).Error, Does.Contain("host_csharp_self"));
		JObject hdrp = Doc();
		hdrp["worker_kind"] = NeuMatExTracerWorkerLoader.KindUnityHdrp;
		Assert.That(LoadDoc(hdrp).Error, Does.Contain("unity_hdrp"));
	}

	[Test]
	public void WrongSchemaOrKind_IsRefused() {
		JObject s = Doc();
		s["schema"] = "other";
		Assert.That(LoadDoc(s).Ok, Is.False);
		JObject k = Doc();
		k["worker_kind"] = "python_worker";
		Assert.That(LoadDoc(k).Ok, Is.False);
	}

	[Test]
	public void BadDecoderOrLmrmId_IsRefused() {
		JObject d = Doc();
		d["decoder_id"] = "abc";
		Assert.That(LoadDoc(d).Ok, Is.False);
		JObject l = Doc();
		l["lmrm_fingerprint"] = "0123456789abcdef";
		Assert.That(LoadDoc(l).Ok, Is.False);
	}

	[Test]
	public void SppAndSteps_OutOfRange_AreRefused() {
		JObject z = Doc();
		z["spp"] = 0;
		Assert.That(LoadDoc(z).Ok, Is.False);
		JObject big = Doc();
		big["steps"] = NeuMatExTracerWorkerLoader.MaxSteps + 1;
		Assert.That(LoadDoc(big).Ok, Is.False);
		JObject frac = Doc();
		frac["spp"] = 1.5;
		Assert.That(LoadDoc(frac).Ok, Is.False);
	}

	[Test]
	public void NoGBuffers_IsRefused_NoFakeGBuffers() {
		JObject d = Doc();
		d["gbuffer_fingerprints"] = new JArray();
		Assert.That(LoadDoc(d).Error, Does.Contain("no fake G-buffers"));
		JObject missing = Doc();
		missing.Remove("gbuffer_fingerprints");
		Assert.That(LoadDoc(missing).Ok, Is.False);
	}

	[Test]
	public void UnregisteredGBuffer_IsRefused() {
		JObject d = Doc();
		d["gbuffer_fingerprints"] = new JArray { NeuMatExExtractRegistry.Fingerprint(Encoding.ASCII.GetBytes("never-extracted")) };
		Assert.That(LoadDoc(d).Error, Does.Contain("not a registered extract output"));
	}

	[Test]
	public void Q_Loop38_NonTextAndOverflowFields_AreRefusedNotThrown() {
		// Loop 38 (b9): object or array fields and an integer beyond long range must return a refusal, not throw.
		var cases = new System.Collections.Generic.List<JObject>();
		JObject d = Doc(); d["schema"] = new JObject(); cases.Add(d);
		d = Doc(); d["worker_kind"] = new JArray(); cases.Add(d);
		d = Doc(); d["decoder_id"] = new JObject(); cases.Add(d);
		d = Doc(); d["lmrm_fingerprint"] = new JArray(); cases.Add(d);
		d = Doc(); d["gbuffer_fingerprints"] = new JArray { new JObject() }; cases.Add(d);
		d = Doc(); d["spp"] = JToken.Parse("100000000000000000000000000000000"); cases.Add(d);
		foreach (JObject c in cases) {
			NeuMatExTracerWorkerLoadResult r = null;
			Assert.DoesNotThrow(() => r = LoadDoc(c), c.ToString());
			Assert.That(r.Ok, Is.False, c.ToString());
		}
	}

	[Test]
	public void GarbageJson_IsRefused() {
		Assert.That(NeuMatExTracerWorkerLoader.Load("not json {").Ok, Is.False);
		Assert.That(NeuMatExTracerWorkerLoader.Load(null).Ok, Is.False);
	}

	[Test]
	public void Source_Loader_NeverSetsSuccessOrMatched() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExTracerWorkerLoader.cs"));
		Assert.That(src, Does.Not.Contain("Success = true"));
		Assert.That(src, Does.Not.Contain("Matched = true"));
		Assert.That(src, Does.Not.Contain("InferenceRan = true"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
	}
}
