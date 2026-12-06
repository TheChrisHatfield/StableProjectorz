using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-57: the path_c_three_net_train bind finishes the job (Done true, Success false, InferComplete false)
// after its bind-lock manifest persists. It never stays in flight, and it never runs train or builds a decoder.
public sealed class NeuMatExPathCBindDoneContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-pathcdone-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject Start(NeuMatExJobApi api) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(1),
		["method"] = NeuMatExJobApi.MethodJobStart,
		["params"] = new JObject {
			["kind"] = NeuMatExJobApi.KindPathCThreeNetTrain,
			["profile"] = "path_c",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis
		}
	});

	static JObject Progress(NeuMatExJobApi api, string jobId) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(2),
		["method"] = NeuMatExJobApi.MethodJobProgress,
		["params"] = new JObject { ["job_id"] = jobId }
	});

	[Test]
	public void PathCBind_WithProject_PersistsManifest_DoneNotSuccess() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);

		string manifestPath = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName, "path_c_train_path_c_bind.json");
		Assert.That(File.Exists(manifestPath), Is.True, "path_c bind manifest lands beside the project");
		JObject m = JObject.Parse(File.ReadAllText(manifestPath));
		Assert.That((bool)m["success"], Is.False);
		Assert.That((bool)m["inference_complete"], Is.False);
		Assert.That((bool)m["train_complete"], Is.False);

		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True, "the bind finishes the job, it does not stay in flight");
		Assert.That((bool)prog["result"]["success"], Is.False);
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("bind"));
	}

	[Test]
	public void PathCBind_WithoutProject_FinishesDoneNotSuccess() {
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);
		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True);
		Assert.That((bool)prog["result"]["success"], Is.False);
	}

	[Test]
	public void Source_PathCBind_FinishesViaApplyBindOrInference_NoRun() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("ApplyBindOrInference(job, false, r.Stage, null);"));
		Assert.That(src, Does.Not.Contain("NeuMatExPathCThreeNetTrain.Run("));
	}
}
