using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-54: A.4 TTO never constructs the seed-21 stand-in. With no A.4 frozen-decoder sidecar wired, the job
// fails at a4_load, even with a valid table5 sidecar beside the .spz (no mixing). Nothing sets Success or InferComplete.
public sealed class NeuMatExTtoA4FailClosedContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-tta4-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject StartTto(NeuMatExJobApi api, string layout) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(1),
		["method"] = NeuMatExJobApi.MethodJobStart,
		["params"] = new JObject {
			["kind"] = NeuMatExJobApi.KindTto,
			["profile"] = "mvp",
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = layout
		}
	});

	[Test]
	public void A4Tto_WithProject_FailsAtA4Load() {
		NeuMatExProjectContext.SetLastSpz(spz);
		JObject env = StartTto(new NeuMatExJobApi(), NeuMatExDecoderLayout.A4Extract);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		string err = (string)env["result"]["host_error"] ?? string.Empty;
		Assert.That(err, Does.Contain("a4_load"));
		Assert.That(err, Does.Contain("fail closed"));
		Assert.That(err, Does.Not.Contain("t10 loader"), "no table5 mix into the A.4 path");
	}

	[Test]
	public void A4Tto_WithValidTable5SidecarBeside_StillFailsAtA4Load() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		source.CopyEvalWeights(out double[][] ew, out double[][] eb);
		source.CopySampleWeights(out double[][] sw, out double[][] sb);
		source.CopyAlbedoWeights(out double[][] aw, out double[][] ab);
		var doc = new JObject {
			["schema"] = NeuMatExT10Table5Loader.Schema,
			["layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id"] = source.DecoderId,
			["eval"] = new JObject { ["w"] = JArray.FromObject(ew), ["b"] = JArray.FromObject(eb) },
			["sample"] = new JObject { ["w"] = JArray.FromObject(sw), ["b"] = JArray.FromObject(sb) },
			["albedo"] = new JObject { ["w"] = JArray.FromObject(aw), ["b"] = JArray.FromObject(ab) }
		};
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), doc.ToString());

		JObject env = StartTto(new NeuMatExJobApi(), NeuMatExDecoderLayout.A4Extract);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("a4_load"));
	}

	[Test]
	public void A4Tto_NeverReportsSuccessOrInferenceComplete() {
		JObject env = StartTto(new NeuMatExJobApi(), NeuMatExDecoderLayout.A4Extract);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((bool)env["result"]["success"], Is.True, "RPC accepted; the host refused");
	}

	[Test]
	public void Source_A4TtoHasNoSeedStandIn() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Not.Contain("new NeuMatExThreeNetBackend(21)"));
		Assert.That(src, Does.Contain("no A.4 TTO frozen-decoder sidecar is wired (fail closed; no seed stand-in)"));
	}
}
