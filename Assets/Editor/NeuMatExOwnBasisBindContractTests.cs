using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-56: own_basis_train has a host bind. After the checkpoint consult passes it persists a bind-only
// manifest and finishes the job with Success false. It never calls the T4c train. Nothing here sets Success or InferComplete.
public sealed class NeuMatExOwnBasisBindContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-ownbind-" + Guid.NewGuid().ToString("N"));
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
			["kind"] = NeuMatExJobApi.KindOwnBasisTrain,
			["profile"] = "mvp",
			["decoder_layout"] = NeuMatExDecoderLayout.A4Extract
		}
	});

	static JObject Progress(NeuMatExJobApi api, string jobId) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(2),
		["method"] = NeuMatExJobApi.MethodJobProgress,
		["params"] = new JObject { ["job_id"] = jobId }
	});

	[Test]
	public void OwnBasisWithProject_PersistsBindManifest_DoneNotSuccess() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);

		string manifestPath = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName, "own_basis_train_mvp_bind.json");
		Assert.That(File.Exists(manifestPath), Is.True, "own_basis bind manifest lands beside the project");
		JObject m = JObject.Parse(File.ReadAllText(manifestPath));
		Assert.That((bool)m["success"], Is.False);
		Assert.That((bool)m["inference_complete"], Is.False);
		Assert.That((bool)m["train_complete"], Is.False);

		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True, "the bind finishes the job");
		Assert.That((bool)prog["result"]["success"], Is.False);
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("bind"));
	}

	[Test]
	public void OwnBasisWithoutProject_FinishesBindOnly_NoManifest() {
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);

		Assert.That(Directory.Exists(Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName)), Is.False);
		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True);
		Assert.That((bool)prog["result"]["success"], Is.False);
	}

	[Test]
	public void Source_OwnBasisBind_NeverCallsT4cTrain() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Not.Contain("NeuMatExExtractThreeNetTrain.Run("));
		Assert.That(src, Does.Contain("\"own_basis_train_\" + (job.Profile ?? \"mvp\")"));
	}
}
