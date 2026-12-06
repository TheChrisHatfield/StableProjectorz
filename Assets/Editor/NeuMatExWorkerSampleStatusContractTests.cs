using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-41: panel worker-sample status. States are none, refused, or unmatched. Matched stays false.
public sealed class NeuMatExWorkerSampleStatusContractTests {

	[SetUp]
	public void Setup() {
		NeuMatExWorkerSampleStatus.Reset();
	}

	[TearDown]
	public void Teardown() {
		NeuMatExWorkerSampleStatus.Reset();
	}

	static JObject Doc(string decoderId) => new JObject {
		["schema"] = NeuMatExWorkerSampleLoader.Schema,
		["worker_kind"] = NeuMatExWorkerSampleLoader.WorkerKind,
		["decoder_id"] = decoderId,
		["eval_dtype"] = NeuMatExShaderBitMatchFixture.EvalDtypeFp64,
		["coord_frame"] = NeuMatExMaterialPackage.CoordFrame,
		["packing"] = NeuMatExShaderBitMatchFixture.PackingLog,
		["atol"] = 1e-4,
		["rtol"] = 1e-3,
		["samples"] = new JArray {
			new JObject {
				["latent6"] = new JArray(0.1, -0.2, 0.3, 0.05, 0.0, -0.1),
				["wi"] = new JArray(0.0, 0.0, 1.0),
				["wo"] = new JArray(0.0, 0.0, 1.0),
				["out5"] = new JArray(0.0, 0.0, 0.0, 0.0, 0.0)
			}
		}
	};

	[Test]
	public void Default_IsNoFile() {
		Assert.That(NeuMatExWorkerSampleStatus.Current, Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void NullOrEmptyJson_IsNoFile() {
		var dec = new NeuMatExEvalDecoder(12);
		Assert.That(NeuMatExWorkerSampleStatus.Record(null, dec), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
		Assert.That(NeuMatExWorkerSampleStatus.Record(string.Empty, dec), Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void GarbageJson_IsRefused() {
		string s = NeuMatExWorkerSampleStatus.Record("not json", new NeuMatExEvalDecoder(12));
		Assert.That(s, Does.StartWith("refused:"));
	}

	[Test]
	public void NoHostDecoder_IsRefused() {
		var dec = new NeuMatExEvalDecoder(12);
		string json = Doc(dec.DecoderId).ToString();
		string s = NeuMatExWorkerSampleStatus.Record(json, null);
		Assert.That(s, Is.EqualTo("refused: no host decoder bound"));
	}

	[Test]
	public void WellFormedFile_ZeroOutput_IsUnmatched_NotMatched() {
		var dec = new NeuMatExEvalDecoder(12);
		string s = NeuMatExWorkerSampleStatus.Record(Doc(dec.DecoderId).ToString(), dec);
		Assert.That(s, Does.StartWith("unmatched:"));
		Assert.That(s, Does.Contain("Matched stays false"));
		Assert.That(s, Does.Not.Contain("refused"));
	}

	[Test]
	public void DecoderIdMismatch_IsUnmatched_NotMatched() {
		var worker = new NeuMatExEvalDecoder(12);
		var host = new NeuMatExEvalDecoder(13);
		string s = NeuMatExWorkerSampleStatus.Record(Doc(worker.DecoderId).ToString(), host);
		Assert.That(s, Does.StartWith("unmatched: 1/1 samples"));
		Assert.That(s, Does.Not.Contain("refused"));
	}

	[Test]
	public void Reset_ReturnsToNoFile() {
		NeuMatExWorkerSampleStatus.Record("not json", new NeuMatExEvalDecoder(12));
		NeuMatExWorkerSampleStatus.Reset();
		Assert.That(NeuMatExWorkerSampleStatus.Current, Is.EqualTo(NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void Panel_StatusText_ShowsWorkerSampleLine_DefaultNoFile() {
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		Assert.That(text, Does.Contain("worker sample: " + NeuMatExWorkerSampleStatus.NoFile));
	}

	[Test]
	public void Panel_StatusText_ReflectsRecordedState() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExWorkerSampleStatus.Record(Doc(dec.DecoderId).ToString(), dec);
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		Assert.That(text, Does.Contain("worker sample: unmatched:"));
	}

	[Test]
	public void States_NeverContainForbiddenCaption_OrMatchedClaim() {
		var dec = new NeuMatExEvalDecoder(12);
		string[] inputs = { null, "not json", Doc(dec.DecoderId).ToString() };
		foreach (string input in inputs) {
			string s = NeuMatExWorkerSampleStatus.Record(input, dec);
			Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(s), Is.False, s);
			Assert.That(s, Does.Not.Contain("bit-identical"));
			Assert.That(s, Does.Not.Contain("MATCH"));
		}
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(NeuMatExWorkerSampleStatus.Record(null, null)), Is.False);
	}

	[Test]
	public void Source_Status_HasNoMatchedTrueAssignment() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExWorkerSampleStatus.cs"));
		Assert.That(src, Does.Not.Contain("Matched = true"));
		Assert.That(src, Does.Not.Contain("matched = true"));
	}
}
