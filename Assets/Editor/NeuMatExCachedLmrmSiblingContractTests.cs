using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-66 (R59): a named cached LMRM fingerprint must resolve to a real G-buffer file in the sibling NeuMatEx/
// folder. Registration alone is not enough, and nothing is invented. Unresolved fails closed at stage cached_lmrm.
// Nothing here sets Success or InferComplete.
public sealed class NeuMatExCachedLmrmSiblingContractTests {

	string root;
	string spz;
	string folder;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-cachedlmrm-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		folder = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName);
		Directory.CreateDirectory(folder);
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		source.CopyEvalWeights(out double[][] ew, out double[][] eb);
		source.CopySampleWeights(out double[][] sw, out double[][] sb);
		source.CopyAlbedoWeights(out double[][] aw, out double[][] ab);
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), new JObject {
			["schema"] = NeuMatExT10Table5Loader.Schema,
			["layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id"] = source.DecoderId,
			["eval"] = new JObject { ["w"] = JArray.FromObject(ew), ["b"] = JArray.FromObject(eb) },
			["sample"] = new JObject { ["w"] = JArray.FromObject(sw), ["b"] = JArray.FromObject(sb) },
			["albedo"] = new JObject { ["w"] = JArray.FromObject(aw), ["b"] = JArray.FromObject(ab) }
		}.ToString());
		NeuMatExProjectContext.SetLastSpz(spz);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static byte[] GBuffer => Encoding.UTF8.GetBytes("cmp66-gbuffer-bytes");

	static JObject StartTto(NeuMatExJobApi api, string fp) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(1),
		["method"] = NeuMatExJobApi.MethodJobStart,
		["params"] = new JObject {
			["kind"] = NeuMatExJobApi.KindTto,
			["profile"] = "mvp",
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["cached_lmrm_fingerprint"] = fp
		}
	});

	static JObject Progress(NeuMatExJobApi api, string jobId) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(2),
		["method"] = NeuMatExJobApi.MethodJobProgress,
		["params"] = new JObject { ["job_id"] = jobId }
	});

	[Test]
	public void RegisteredButNoSiblingFile_FailsAtCachedLmrm() {
		string fp = NeuMatExExtractRegistry.Fingerprint(GBuffer);
		NeuMatExExtractRegistry.Register(fp);
		var api = new NeuMatExJobApi();
		JObject start = StartTto(api, fp);
		Assert.That((bool)start["result"]["host_ok"], Is.False);
		Assert.That((string)start["result"]["host_error"], Does.Contain("cached_lmrm"));
		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("cached_lmrm"));
		Assert.That((bool)prog["result"]["success"], Is.False);
	}

	[Test]
	public void SiblingFileWithDifferentBytes_FailsAtCachedLmrm() {
		string fp = NeuMatExExtractRegistry.Fingerprint(GBuffer);
		NeuMatExExtractRegistry.Register(fp);
		File.WriteAllBytes(Path.Combine(folder, "other.bin"), Encoding.UTF8.GetBytes("not-the-gbuffer"));
		JObject start = StartTto(new NeuMatExJobApi(), fp);
		Assert.That((string)start["result"]["host_error"], Does.Contain("cached_lmrm"));
		Assert.That((string)start["result"]["host_error"], Does.Not.Contain("NVDiffRecMC OPEN"));
	}

	[Test]
	public void SiblingFileMatches_PassesResolution() {
		string fp = NeuMatExExtractRegistry.Fingerprint(GBuffer);
		NeuMatExExtractRegistry.Register(fp);
		File.WriteAllBytes(Path.Combine(folder, "g.bin"), GBuffer);
		JObject start = StartTto(new NeuMatExJobApi(), fp);
		Assert.That((string)start["result"]["host_error"] ?? string.Empty, Does.Not.Contain("cached_lmrm"));
		Assert.That((string)start["result"]["host_error"], Does.Contain("crf_unwired"));
	}

	[Test]
	public void Source_TtoResolvesSiblingBeforeRun() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		int resolve = src.IndexOf("TryResolveCachedLmrmSibling(NeuMatExProjectContext.LastSpzPath", StringComparison.Ordinal);
		int run = src.IndexOf("var r = NeuMatExTto.Run(new NeuMatExTtoJob {", StringComparison.Ordinal);
		Assert.That(resolve, Is.GreaterThan(0));
		Assert.That(resolve, Is.LessThan(run), "sibling G-buffer resolution happens before the TTO run");
		Assert.That(src, Does.Contain("ApplyHostFail(job, false, cachedErr, \"cached_lmrm\")"));
	}
}
