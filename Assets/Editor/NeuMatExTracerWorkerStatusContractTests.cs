using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-43: panel tracer-worker status. States are none, refused, or shape accepted. TTO success stays false.
public sealed class NeuMatExTracerWorkerStatusContractTests {

	static readonly string Decoder = "sha256:" + new string('b', 64);
	static readonly string Lmrm = "sha256:" + new string('c', 64);
	static string registeredGb;

	[SetUp]
	public void Setup() {
		NeuMatExTracerWorkerStatus.Reset();
		NeuMatExExtractRegistry.ClearAll();
		registeredGb = NeuMatExExtractRegistry.Fingerprint(Encoding.ASCII.GetBytes("extract-output-status"));
		NeuMatExExtractRegistry.Register(registeredGb);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExTracerWorkerStatus.Reset();
		NeuMatExExtractRegistry.ClearAll();
	}

	static string Manifest() => new JObject {
		["schema"] = NeuMatExTracerWorkerLoader.Schema,
		["worker_kind"] = NeuMatExTracerWorkerLoader.WorkerKind,
		["decoder_id"] = Decoder,
		["lmrm_fingerprint"] = Lmrm,
		["spp"] = 16,
		["steps"] = 50,
		["gbuffer_fingerprints"] = new JArray { registeredGb }
	}.ToString();

	[Test]
	public void Default_IsNoFile() {
		Assert.That(NeuMatExTracerWorkerStatus.Current, Is.EqualTo(NeuMatExTracerWorkerStatus.NoFile));
	}

	[Test]
	public void NullOrEmpty_IsNoFile() {
		Assert.That(NeuMatExTracerWorkerStatus.Record(null), Is.EqualTo(NeuMatExTracerWorkerStatus.NoFile));
		Assert.That(NeuMatExTracerWorkerStatus.Record(string.Empty), Is.EqualTo(NeuMatExTracerWorkerStatus.NoFile));
	}

	[Test]
	public void HostSelfManifest_IsRefused() {
		string json = Manifest().Replace(NeuMatExTracerWorkerLoader.WorkerKind, NeuMatExTracerWorkerLoader.KindHostSelf);
		Assert.That(NeuMatExTracerWorkerStatus.Record(json), Does.StartWith("refused:"));
	}

	[Test]
	public void WellFormedManifest_IsShapeAccepted_NotSuccess() {
		string s = NeuMatExTracerWorkerStatus.Record(Manifest());
		Assert.That(s, Is.EqualTo(NeuMatExTracerWorkerStatus.ShapeAcceptedNote));
		Assert.That(s, Does.Contain("TTO success false"));
		Assert.That(s, Does.Not.Contain("success:"));
	}

	[Test]
	public void Reset_ReturnsToNoFile() {
		NeuMatExTracerWorkerStatus.Record(Manifest());
		NeuMatExTracerWorkerStatus.Reset();
		Assert.That(NeuMatExTracerWorkerStatus.Current, Is.EqualTo(NeuMatExTracerWorkerStatus.NoFile));
	}

	[Test]
	public void Panel_StatusText_ShowsTracerLine_DefaultNoFile() {
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		Assert.That(text, Does.Contain("tracer worker: " + NeuMatExTracerWorkerStatus.NoFile));
		Assert.That(text, Does.Contain("worker sample: "));
	}

	[Test]
	public void Panel_StatusText_ReflectsRecordedTracerState() {
		NeuMatExTracerWorkerStatus.Record("not json");
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		Assert.That(text, Does.Contain("tracer worker: refused:"));
	}

	[Test]
	public void States_NeverContainForbiddenCaption_OrSuccessOrPresetClaim() {
		string[] inputs = { null, "not json", Manifest() };
		foreach (string input in inputs) {
			string s = NeuMatExTracerWorkerStatus.Record(input);
			Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(s), Is.False, s);
			Assert.That(s, Does.Not.Contain("128 spp"));
			Assert.That(s, Does.Not.Contain("1000 steps"));
			Assert.That(s, Does.Not.Contain("bit-identical"));
		}
	}

	[Test]
	public void Source_Status_NeverSetsSuccess() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExTracerWorkerStatus.cs"));
		Assert.That(src, Does.Not.Contain("Success = true"));
		Assert.That(src, Does.Not.Contain("Matched = true"));
	}
}
