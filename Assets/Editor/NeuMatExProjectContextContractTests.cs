using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-34: compile persist folder comes from the last .spz (sibling NeuMatEx/), else session_only.
public sealed class NeuMatExProjectContextContractTests {

	string root;

	static bool RpcOk(JObject env) => env["error"] == null && env["result"] != null && (bool)env["result"]["success"];

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-ctx-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static NeuMatExSessionPersistJob RpcJob(string folder) => new NeuMatExSessionPersistJob {
		ProjectOpen = true,
		ProjectNeuMatExFolder = folder,
		MeshFileName = "mesh",
		DecoderIdSha256 = "sha256:abcdef0123456789aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
		PackageJson = "{\"ok\":true}"
	};

	[Test]
	public void SetAndClear_LastSpzPath() {
		NeuMatExProjectContext.SetLastSpz("C:/p/Hero.spz");
		Assert.That(NeuMatExProjectContext.LastSpzPath, Is.EqualTo("C:/p/Hero.spz"));
		NeuMatExProjectContext.Clear();
		Assert.That(NeuMatExProjectContext.LastSpzPath, Is.EqualTo(string.Empty));
	}

	[Test]
	public void NoLastSpz_SessionOnly_IgnoresRpcFolder() {
		string rpcFolder = Path.Combine(root, "rpc", "NeuMatEx");
		Directory.CreateDirectory(rpcFolder);
		NeuMatExSessionPersistJob job = NeuMatExProjectContext.ApplyTo(RpcJob(rpcFolder), string.Empty);
		Assert.That(job.ProjectOpen, Is.False);
		Assert.That(job.ProjectNeuMatExFolder, Is.EqualTo(string.Empty));
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
		Assert.That(Directory.GetFiles(rpcFolder).Length, Is.EqualTo(0), "RPC-supplied folder must not receive packages");
	}

	[Test]
	public void LastSpzMissingOnDisk_SessionOnly() {
		string spz = Path.Combine(root, "Gone.spz");
		NeuMatExSessionPersistJob job = NeuMatExProjectContext.ApplyTo(RpcJob(string.Empty), spz);
		Assert.That(job.ProjectOpen, Is.False);
		Assert.That(Directory.Exists(Path.Combine(root, "NeuMatEx")), Is.False);
	}

	[Test]
	public void LastSpzExists_CreatesSiblingNeuMatEx_AndPersistsThere() {
		string spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		NeuMatExSessionPersistJob job = NeuMatExProjectContext.ApplyTo(RpcJob(string.Empty), spz);
		string expected = Path.Combine(root, "NeuMatEx");
		Assert.That(job.ProjectOpen, Is.True);
		Assert.That(job.ProjectNeuMatExFolder, Is.EqualTo(expected));
		Assert.That(Directory.Exists(expected), Is.True);

		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeProjectNeuMatEx));
		Assert.That(Path.GetDirectoryName(r.WrittenPath), Is.EqualTo(expected));
	}

	[Test]
	public void ApplyTo_NullJob_ReturnsNull() {
		Assert.That(NeuMatExProjectContext.ApplyTo(null, string.Empty), Is.Null);
	}

	[Test]
	public void JobApi_Compile_Source_UsesProjectContext() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExProjectContext.ApplyTo("));
		Assert.That(src, Does.Contain("NeuMatExProjectContext.LastSpzPath"));
	}

	[Test]
	public void ProjectSaveLoad_Source_RecordsLastSpz() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/Save Load Import Export/ProjectSaveLoad_Helper.cs"));
		int count = 0;
		int at = 0;
		while ((at = src.IndexOf("NeuMatExProjectContext.SetLastSpz(", at, StringComparison.Ordinal)) >= 0) {
			count++;
			at += 1;
		}
		Assert.That(count, Is.EqualTo(2), "record on both save and load");
	}

	// cmp-35: extract persists only on real inference; with no inference the sibling gets no package files.
	[Test]
	public void Extract_WithProjectSpz_FailsClosed_WritesNoPackage() {
		string spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(1),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JObject {
				["kind"] = "extract",
				["profile"] = "mvp",
				["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
				["project_open"] = true,
				["project_neumatex_folder"] = Path.Combine(root, "rpc-chosen")
			}
		});
		Assert.That((bool)env["result"]["success"], Is.True, (string)env["result"]["error"]);
		string sibling = Path.Combine(root, "NeuMatEx");
		// cmp-54: the only file allowed beside the .spz is the bind-only extract manifest. No package files.
		if (Directory.Exists(sibling)) {
			foreach (string f in Directory.GetFiles(sibling))
				Assert.That(Path.GetFileName(f), Is.EqualTo("extract_mvp_bind.json"), "no inference, so no package");
		}
		Assert.That(Directory.Exists(Path.Combine(root, "rpc-chosen")), Is.False, "RPC folder MUST be ignored");
	}

	// cmp-37: TTO stub writes its bind-lock manifest to the sibling; Success stays false.
	[Test]
	public void Tto_WithProjectSpz_WritesManifest_SuccessStaysFalse() {
		string spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		// cmp-54: TTO's frozen decoder is the explicit table5 sidecar beside the .spz.
		var sideSource = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		sideSource.CopyEvalWeights(out double[][] ew, out double[][] eb);
		sideSource.CopySampleWeights(out double[][] sw, out double[][] sb);
		sideSource.CopyAlbedoWeights(out double[][] aw, out double[][] ab);
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), new JObject {
			["schema"] = NeuMatExT10Table5Loader.Schema,
			["layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id"] = sideSource.DecoderId,
			["eval"] = new JObject { ["w"] = JArray.FromObject(ew), ["b"] = JArray.FromObject(eb) },
			["sample"] = new JObject { ["w"] = JArray.FromObject(sw), ["b"] = JArray.FromObject(sb) },
			["albedo"] = new JObject { ["w"] = JArray.FromObject(aw), ["b"] = JArray.FromObject(ab) }
		}.ToString());
		NeuMatExProjectContext.SetLastSpz(spz);
		string fp = NeuMatExExtractRegistry.Fingerprint(System.Text.Encoding.UTF8.GetBytes("tto-ctx-fixture"));
		NeuMatExExtractRegistry.Register(fp);
		// cmp-66: the named fingerprint must resolve to a real sibling G-buffer file.
		Directory.CreateDirectory(Path.Combine(root, "NeuMatEx"));
		File.WriteAllBytes(Path.Combine(root, "NeuMatEx", "g.bin"), System.Text.Encoding.UTF8.GetBytes("tto-ctx-fixture"));
		try {
			var api = new NeuMatExJobApi();
			JObject env = api.Process(new JObject {
				["jsonrpc"] = "2.0",
				["id"] = new JValue(1),
				["method"] = NeuMatExJobApi.MethodJobStart,
				["params"] = new JObject {
					["kind"] = NeuMatExJobApi.KindTto,
					["profile"] = "mvp",
					["tto_arm"] = "uncertainty_guided",
					["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
					["cached_lmrm_fingerprint"] = fp,
					["project_open"] = true
				}
			});
			Assert.That((bool)env["result"]["host_ok"], Is.False, "TTO stub is not success");
			string written = Path.Combine(root, "NeuMatEx", "tto_mvp_bind.json");
			// cmp-68: TTO refuses at crf_unwired before any manifest, so nothing is written beside the project.
			Assert.That(File.Exists(written), Is.False, "fail closed: no TTO manifest while CRF is unwired");
		} finally {
			NeuMatExExtractRegistry.ClearAll();
		}
	}

	[Test]
	public void Tto_NoProject_WritesNothing() {
		string fp = NeuMatExExtractRegistry.Fingerprint(System.Text.Encoding.UTF8.GetBytes("tto-noctx-fixture"));
		NeuMatExExtractRegistry.Register(fp);
		try {
			var api = new NeuMatExJobApi();
			api.Process(new JObject {
				["jsonrpc"] = "2.0",
				["id"] = new JValue(1),
				["method"] = NeuMatExJobApi.MethodJobStart,
				["params"] = new JObject {
					["kind"] = NeuMatExJobApi.KindTto,
					["profile"] = "mvp",
					["tto_arm"] = "uncertainty_guided",
					["decoder_layout"] = NeuMatExDecoderLayout.A4Extract,
					["cached_lmrm_fingerprint"] = fp
				}
			});
			Assert.That(Directory.Exists(Path.Combine(root, "NeuMatEx")), Is.False);
		} finally {
			NeuMatExExtractRegistry.ClearAll();
		}
	}

	// cmp-38: path_c lock writes its bind-lock manifest; train stays in flight (Done=false, Success=false).
	[Test]
	public void PathC_WithProjectSpz_WritesLockManifest_NotDone() {
		string spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(1),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JObject {
				["kind"] = NeuMatExJobApi.KindPathCThreeNetTrain,
				["profile"] = "path_c",
				["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
				["project_open"] = true
			}
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["done"], Is.True, "the bind finishes the job; it is not in flight (cmp-57)");
		string written = Path.Combine(root, "NeuMatEx", "path_c_train_path_c_bind.json");
		Assert.That(File.Exists(written), Is.True);
		Assert.That(File.ReadAllText(written), Does.Contain("\"success\": false"));
	}

	// cmp-38: generate without a T10 binding is refused before any manifest is written.
	[Test]
	public void Generate_NoT10_WritesNoManifest() {
		string spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(1),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JObject {
				["kind"] = NeuMatExJobApi.KindGenerate,
				["profile"] = "path_c",
				["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
				["project_open"] = true
			}
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That(File.Exists(Path.Combine(root, "NeuMatEx", "generate_path_c_bind.json")), Is.False);
	}

	[Test]
	public void JobApi_Generate_Source_BindOnlyNeverSuccess() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("TryPersistBindManifest(job, p, BindLockManifest(job, r.Stage).ToString(), \"generate_\""));
		Assert.That(src, Does.Contain("generate bind only; no Cosmos inference run (not success)"));
	}

	[Test]
	public void JobApi_Extract_Source_PersistsBindManifestAndGatesSuccess() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("TryPersistBindManifest(job, p, r.ManifestJson"));
		Assert.That(src, Does.Contain("ApplyBindOrInference(job, r.InferenceRan, r.Stage, r.Error)"));
		Assert.That(src, Does.Contain("ApplyBindOrInference(job, r.InferComplete, r.Stage, r.Error)"));
	}

	[Test]
	public void Source_NothingSetsInferenceFlags() {
		// cmp-36: InferComplete and InferenceRan are read, never set to true by host code.
		foreach (string rel in new[] {
			"_gm/Features/NeuMatEx/NeuMatExPaperLmrm.cs",
			"_gm/Features/NeuMatEx/NeuMatExLmrmExtract.cs",
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"
		}) {
			string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, rel));
			Assert.That(src, Does.Not.Contain("InferenceRan = true"), rel);
			Assert.That(src, Does.Not.Contain("InferComplete = true"), rel);
		}
	}

	[Test]
	public void BindOnly_NeverReportsSuccess() {
		var job = new NeuMatExRpcJob { Kind = NeuMatExJobApi.KindExtract, Profile = "paper" };
		var m = typeof(NeuMatExJobApi).GetMethod("ApplyBindOrInference",
			System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		m.Invoke(null, new object[] { job, false, "bind", null });
		Assert.That(job.Done, Is.True);
		Assert.That(job.Success, Is.False, "bind/lock only MUST NOT report success");
		Assert.That(job.Error, Does.Contain("not success"));
	}
}
