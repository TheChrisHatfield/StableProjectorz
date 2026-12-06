using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-68: the TTO CRF step is not wired. A TTO whose stub would succeed fails closed at stage crf_unwired.
// It is never reported as a success, and no TTO bind manifest is written. Nothing here sets Success or InferComplete.
public sealed class NeuMatExCrfUnwiredContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-crf-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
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

	[Test]
	public void CrfIsNotWired_Constant() {
		Assert.That(NeuMatExTto.CrfWired, Is.False);
	}

	[Test]
	public void StubOkTto_FailsAtCrfUnwired_NotSuccess_NoManifest() {
		var gbuf = System.Text.Encoding.UTF8.GetBytes("cmp68-gbuffer");
		string fp = NeuMatExExtractRegistry.Fingerprint(gbuf);
		NeuMatExExtractRegistry.Register(fp);
		string folder = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName);
		Directory.CreateDirectory(folder);
		File.WriteAllBytes(Path.Combine(folder, "g.bin"), gbuf);

		var api = new NeuMatExJobApi();
		JObject start = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(1),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JObject {
				["kind"] = NeuMatExJobApi.KindTto,
				["profile"] = "mvp",
				["tto_arm"] = "pbr_only",
				["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis
			}
		});
		JObject prog = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(2),
			["method"] = NeuMatExJobApi.MethodJobProgress,
			["params"] = new JObject { ["job_id"] = (string)start["result"]["job_id"] }
		});
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("crf_unwired"));
		Assert.That((bool)prog["result"]["success"], Is.False);
		Assert.That((bool)start["result"]["host_ok"], Is.False);
		Assert.That(File.Exists(Path.Combine(folder, "tto_mvp_bind.json")), Is.False, "no TTO manifest while CRF is unwired");
	}

	[Test]
	public void Source_CrfGateSitsAfterRunAndBeforeManifest() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		int run = src.IndexOf("var r = NeuMatExTto.Run(new NeuMatExTtoJob {", StringComparison.Ordinal);
		int gate = src.IndexOf("if (r.Ok && !NeuMatExTto.CrfWired)", StringComparison.Ordinal);
		int manifest = src.IndexOf("\"tto_\" + (job.Profile ?? \"mvp\")", StringComparison.Ordinal);
		Assert.That(run, Is.GreaterThan(0));
		Assert.That(gate, Is.GreaterThan(run));
		Assert.That(manifest, Is.GreaterThan(gate), "the CRF gate fires before any TTO manifest is written");
	}
}
