using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-54: table5 TTO takes its frozen decoder from the explicit sidecar, like generate does. No CreateTable5
// stand-in. Missing or invalid sidecar fails the job at t10_load. TTO Success stays false and the stub is not 1000-step.
public sealed class NeuMatExTtoT10LoaderWiringContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-ttot10-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject Sidecar(NeuMatExThreeNetBackend net) {
		net.CopyEvalWeights(out double[][] ew, out double[][] eb);
		net.CopySampleWeights(out double[][] sw, out double[][] sb);
		net.CopyAlbedoWeights(out double[][] aw, out double[][] ab);
		return new JObject {
			["schema"] = NeuMatExT10Table5Loader.Schema,
			["layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id"] = net.DecoderId,
			["eval"] = new JObject { ["w"] = JArray.FromObject(ew), ["b"] = JArray.FromObject(eb) },
			["sample"] = new JObject { ["w"] = JArray.FromObject(sw), ["b"] = JArray.FromObject(sb) },
			["albedo"] = new JObject { ["w"] = JArray.FromObject(aw), ["b"] = JArray.FromObject(ab) }
		};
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
	public void Table5Tto_MissingSidecar_FailsAtT10Load() {
		NeuMatExProjectContext.SetLastSpz(spz);
		JObject env = StartTto(new NeuMatExJobApi(), NeuMatExDecoderLayout.Table5TrmBasis);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("t10 loader not wired"));
	}

	[Test]
	public void Table5Tto_ValidSidecar_LoadsFrozenDecoder_StaysNotSuccess() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), Sidecar(source).ToString());
		JObject env = StartTto(new NeuMatExJobApi(), NeuMatExDecoderLayout.Table5TrmBasis);
		Assert.That((bool)env["result"]["host_ok"], Is.False, "TTO stub is never host success");
		string err = (string)env["result"]["host_error"] ?? string.Empty;
		Assert.That(err, Does.Not.Contain("t10 loader not wired"), "the sidecar frozen decoder loaded");
	}

	[Test]
	public void Source_TtoTable5_NoCreateTable5StandIn() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Not.Contain("CreateTable5(21)"));
		Assert.That(src, Does.Contain("NeuMatExT10Table5Loader.TryLoadBeside(NeuMatExProjectContext.LastSpzPath); if (!ttoT10.Ok)"));
	}
}
