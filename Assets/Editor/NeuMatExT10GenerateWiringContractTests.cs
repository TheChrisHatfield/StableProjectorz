using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53: generate's T10 comes from the explicit table5 sidecar. Missing sidecar fails the job. A.4 is refused.
// Cosmos stays unwired, so a valid sidecar still ends at Run's Cosmos refusal. Nothing sets Success or InferComplete.
public sealed class NeuMatExT10GenerateWiringContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-t10gen-" + Guid.NewGuid().ToString("N"));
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

	static JObject StartGenerate(NeuMatExJobApi api, string layout) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(1),
		["method"] = NeuMatExJobApi.MethodJobStart,
		["params"] = new JObject {
			["kind"] = NeuMatExJobApi.KindGenerate,
			["profile"] = "path_c",
			["decoder_layout"] = layout
		}
	});

	[Test]
	public void MissingSidecar_FailsGenerateAtT10Load() {
		NeuMatExProjectContext.SetLastSpz(spz);
		JObject env = StartGenerate(new NeuMatExJobApi(), NeuMatExDecoderLayout.Table5TrmBasis);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("t10 loader not wired"));
		Assert.That((bool)env["result"]["success"], Is.True, "RPC accepted; the host refused");
	}

	[Test]
	public void ValidSidecar_BindsT10_WritesBindLockManifest_NotSuccess() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), Sidecar(source).ToString());
		JObject env = StartGenerate(new NeuMatExJobApi(), NeuMatExDecoderLayout.Table5TrmBasis);
		Assert.That((bool)env["result"]["host_ok"], Is.False, "bind only is never host success");
		string err = (string)env["result"]["host_error"];
		Assert.That(err, Does.Contain("bind only"));
		Assert.That(err, Does.Contain("not success"));

		string manifestPath = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName, "generate_path_c_bind.json");
		Assert.That(File.Exists(manifestPath), Is.True, "bind-lock manifest written beside the project");
		JObject m = JObject.Parse(File.ReadAllText(manifestPath));
		Assert.That((bool)m["success"], Is.False);
		Assert.That((bool)m["inference_complete"], Is.False);
	}

	[Test]
	public void A4Layout_IsRefusedForGenerate() {
		NeuMatExProjectContext.SetLastSpz(spz);
		JObject env = StartGenerate(new NeuMatExJobApi(), NeuMatExDecoderLayout.A4Extract);
		Assert.That((bool)env["result"]["success"], Is.False, "A.4 never binds to path_c generate");
	}

	[Test]
	public void Source_GenerateUsesSidecarDecoder_NotNull() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExT10Table5Loader.TryLoadBeside(NeuMatExProjectContext.LastSpzPath)"));
		Assert.That(src, Does.Contain("T10 = t10Load.Decoder"));
		Assert.That(src, Does.Not.Contain("T10 = null"));
	}
}
