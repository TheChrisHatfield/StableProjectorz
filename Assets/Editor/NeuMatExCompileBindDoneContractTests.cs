using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-58: compile (mvp_eval_only persist) is bind-only at the host. After the session persist (and the
// optional paint bind) it finishes the job with Done true and Success false. It never reports a shader or HLSL
// compile success, and InferComplete stays false.
public sealed class NeuMatExCompileBindDoneContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-compiledone-" + Guid.NewGuid().ToString("N"));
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
			["kind"] = NeuMatExJobApi.KindCompile,
			["profile"] = "mvp"
		}
	});

	static JObject Progress(NeuMatExJobApi api, string jobId) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(2),
		["method"] = NeuMatExJobApi.MethodJobProgress,
		["params"] = new JObject { ["job_id"] = jobId }
	});

	[Test]
	public void CompileWithProject_PersistsThenFinishesBindOnly() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);
		Assert.That((bool)start["result"]["host_ok"], Is.False, "compile persist is never a host success");

		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True, "compile does not stay in flight");
		Assert.That((bool)prog["result"]["success"], Is.False, "no shader or HLSL compile success is claimed");
	}

	[Test]
	public void CompileWithoutProject_FinishesBindOnly() {
		var api = new NeuMatExJobApi();
		JObject start = Start(api);
		Assert.That((bool)start["result"]["success"], Is.True, (string)start["result"]["error"]);
		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True);
		Assert.That((bool)prog["result"]["success"], Is.False);
	}

	[Test]
	public void Source_CompileBranch_FinishesViaApplyBindOrInference() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("ApplyBindOrInference(job, false, job.Stage, null);"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
	}
}
