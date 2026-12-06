using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T12 / R210: CUDA/Python worker-sample loader is fail-closed. Matched stays false in this slice.
// No bit-identity claim. Host values labelled as a worker below are a REFUSAL test, not evidence of a match.
public sealed class NeuMatExWorkerSampleContractTests {

	static JArray OneSample(double[] out5) => new JArray {
		new JObject {
			["latent6"] = new JArray(0.1, -0.2, 0.3, 0.05, 0.0, -0.1),
			["wi"] = new JArray(0.0, 0.0, 1.0),
			["wo"] = new JArray(0.0, 0.0, 1.0),
			["out5"] = new JArray(out5[0], out5[1], out5[2], out5[3], out5[4])
		}
	};

	static JObject Doc(string decoderId, JArray samples) => new JObject {
		["schema"] = NeuMatExWorkerSampleLoader.Schema,
		["worker_kind"] = NeuMatExWorkerSampleLoader.WorkerKind,
		["decoder_id"] = decoderId,
		["eval_dtype"] = NeuMatExShaderBitMatchFixture.EvalDtypeFp64,
		["coord_frame"] = NeuMatExMaterialPackage.CoordFrame,
		["packing"] = NeuMatExShaderBitMatchFixture.PackingLog,
		["atol"] = 1e-4,
		["rtol"] = 1e-3,
		["samples"] = samples
	};

	static readonly double[] Zeros = { 0, 0, 0, 0, 0 };

	static NeuMatExWorkerSampleLoadResult LoadDoc(JObject doc) => NeuMatExWorkerSampleLoader.Load(doc.ToString());

	[Test]
	public void WellFormedCudaFile_Loads() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExWorkerSampleLoadResult r = LoadDoc(Doc(dec.DecoderId, OneSample(Zeros)));
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Set.Samples.Count, Is.EqualTo(1));
		Assert.That(r.Set.DecoderId, Is.EqualTo(dec.DecoderId));
	}

	[Test]
	public void HostSelfKind_IsRefused() {
		JObject d = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		d["worker_kind"] = NeuMatExShaderBitMatchFixture.WorkerKindHostSelf;
		NeuMatExWorkerSampleLoadResult r = LoadDoc(d);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("host_csharp_self"));
	}

	[Test]
	public void OtherWorkerKind_IsRefused() {
		JObject d = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		d["worker_kind"] = "python_worker";
		Assert.That(LoadDoc(d).Ok, Is.False);
	}

	[Test]
	public void WrongSchema_IsRefused() {
		JObject d = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		d["schema"] = "other";
		Assert.That(LoadDoc(d).Ok, Is.False);
	}

	[Test]
	public void BadDecoderId_IsRefused() {
		Assert.That(LoadDoc(Doc("abc", OneSample(Zeros))).Ok, Is.False);
		Assert.That(LoadDoc(Doc("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", OneSample(Zeros))).Ok,
			Is.False, "bare hex without sha256: prefix");
	}

	[Test]
	public void WrongPackingOrFrame_IsRefused() {
		JObject p = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		p["packing"] = "[something else]";
		Assert.That(LoadDoc(p).Ok, Is.False);
		JObject f = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		f["coord_frame"] = "world";
		Assert.That(LoadDoc(f).Ok, Is.False);
	}

	[Test]
	public void MissingOrZeroTolerance_IsRefused() {
		JObject a = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		a.Remove("atol");
		Assert.That(LoadDoc(a).Ok, Is.False, "atol must be written on the manifest, not defaulted");
		JObject b = Doc(new NeuMatExEvalDecoder(12).DecoderId, OneSample(Zeros));
		b["rtol"] = 0.0;
		Assert.That(LoadDoc(b).Ok, Is.False);
	}

	[Test]
	public void ZeroSamples_IsRefused() {
		Assert.That(LoadDoc(Doc(new NeuMatExEvalDecoder(12).DecoderId, new JArray())).Ok, Is.False);
	}

	[Test]
	public void WrongLengthOrNullValue_IsRefused() {
		JArray shortOut = new JArray { new JObject {
			["latent6"] = new JArray(0.1, 0.1, 0.1, 0.1, 0.1, 0.1),
			["wi"] = new JArray(0.0, 0.0, 1.0),
			["wo"] = new JArray(0.0, 0.0, 1.0),
			["out5"] = new JArray(0.0, 0.0, 0.0)
		} };
		Assert.That(LoadDoc(Doc(new NeuMatExEvalDecoder(12).DecoderId, shortOut)).Ok, Is.False);

		JArray nullOut = new JArray { new JObject {
			["latent6"] = new JArray(0.1, 0.1, 0.1, 0.1, 0.1, 0.1),
			["wi"] = new JArray(0.0, 0.0, 1.0),
			["wo"] = new JArray(0.0, 0.0, 1.0),
			["out5"] = new JArray(0.0, null, 0.0, 0.0, 0.0)
		} };
		Assert.That(LoadDoc(Doc(new NeuMatExEvalDecoder(12).DecoderId, nullOut)).Ok, Is.False);
	}

	[Test]
	public void Garbage_IsRefused() {
		Assert.That(NeuMatExWorkerSampleLoader.Load("not json {").Ok, Is.False);
		Assert.That(NeuMatExWorkerSampleLoader.Load(null).Ok, Is.False);
	}

	[Test]
	public void Check_DecoderIdMismatch_FailsClosed() {
		var worker = new NeuMatExEvalDecoder(12);
		var host = new NeuMatExEvalDecoder(13);
		NeuMatExWorkerSampleLoadResult r = LoadDoc(Doc(worker.DecoderId, OneSample(Zeros)));
		Assert.That(r.Ok, Is.True, r.Error);
		NeuMatExShaderBitMatchResult c = NeuMatExWorkerSampleCheck.Check(host, r.Set, 0);
		Assert.That(c.Ok, Is.False);
		Assert.That(c.Matched, Is.False);
		Assert.That(c.Error, Does.Contain("decoder_id"));
	}

	[Test]
	public void Check_ZeroWorkerOutput_DoesNotMatch() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExWorkerSampleLoadResult r = LoadDoc(Doc(dec.DecoderId, OneSample(Zeros)));
		Assert.That(r.Ok, Is.True, r.Error);
		NeuMatExShaderBitMatchResult c = NeuMatExWorkerSampleCheck.Check(dec, r.Set, 0);
		Assert.That(c.Matched, Is.False);
		Assert.That(c.Ok, Is.False);
		Assert.That(c.MayClaimNeuralPathTrace, Is.False);
	}

	// REFUSAL test: host values relabelled as a CUDA worker must still not match (fixture refuses the claim).
	// This is not evidence that the worker matches anything.
	[Test]
	public void Check_HostValuesLabelledCuda_StillNotMatched_InThisSlice() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExVec3 z = new NeuMatExVec3(0.0, 0.0, 1.0);
		var latent = new double[] { 0.1, -0.2, 0.3, 0.05, 0.0, -0.1 };
		NeuMatExEvalOutput host = dec.Forward(latent, z, z);
		double[] out5 = { host.FNeu.X, host.FNeu.Y, host.FNeu.Z, host.TNeu, host.RNeu };
		NeuMatExWorkerSampleLoadResult r = LoadDoc(Doc(dec.DecoderId, OneSample(out5)));
		Assert.That(r.Ok, Is.True, r.Error);
		NeuMatExShaderBitMatchResult c = NeuMatExWorkerSampleCheck.Check(dec, r.Set, 0);
		Assert.That(c.Matched, Is.False, "Matched MUST stay false in this slice");
		Assert.That(c.MayClaimNeuralPathTrace, Is.False);
	}

	[Test]
	public void Check_IndexOutOfRange_Throws() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExWorkerSampleLoadResult r = LoadDoc(Doc(dec.DecoderId, OneSample(Zeros)));
		Assert.Throws<ArgumentOutOfRangeException>(() => NeuMatExWorkerSampleCheck.Check(dec, r.Set, 5));
	}

	// t9 loop 25: a worker_kind that is a JSON object used to throw InvalidCastException out of Load, which the
	// panel refresh calls directly. Load must refuse with an Error.
	[Test]
	public void Q_Loop25_NonStringWorkerKind_RefusesInsteadOfThrowing() {
		JObject d = Doc("sha256:" + new string('a', 64), OneSample(new double[] { 0.1, 0.2, 0.3, 0.4, 0.5 }));
		d["worker_kind"] = new JObject { ["x"] = 1 };
		NeuMatExWorkerSampleLoadResult r = null;
		Assert.DoesNotThrow(() => r = NeuMatExWorkerSampleLoader.Load(d.ToString()));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Is.Not.Empty);
	}

	[Test]
	public void Source_Loader_NeverSetsMatched() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExWorkerSampleLoader.cs"));
		Assert.That(src, Does.Not.Contain("Matched = true"));
		Assert.That(src, Does.Not.Contain("matched = true"));
	}
}
