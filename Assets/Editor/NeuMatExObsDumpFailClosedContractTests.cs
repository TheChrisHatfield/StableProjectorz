using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-63 (pipe-2): the extract live-pixel dump is fail-closed. It runs after the view capture and the bind
// manifest, uses the enabled view count (cap 6), and stops at stage obs_dump when no live view RT can be rendered.
// EditMode has no live UserCameras_MGR, so no observation PNG may be written. Nothing here sets Success or InferComplete.
public sealed class NeuMatExObsDumpFailClosedContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-obsfc-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject StartExtract(NeuMatExJobApi api) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(1),
		["method"] = NeuMatExJobApi.MethodJobStart,
		["params"] = new JObject {
			["kind"] = NeuMatExJobApi.KindExtract,
			["profile"] = "mvp",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		}
	});

	static JObject Progress(NeuMatExJobApi api, string jobId) => api.Process(new JObject {
		["jsonrpc"] = "2.0",
		["id"] = new JValue(2),
		["method"] = NeuMatExJobApi.MethodJobProgress,
		["params"] = new JObject { ["job_id"] = jobId }
	});

	[Test]
	public void ExtractDump_NoLiveRts_FailsAtObsDump_NoPngWritten() {
		NeuMatExProjectContext.SetLastSpz(spz);
		var api = new NeuMatExJobApi();
		JObject start = StartExtract(api);
		Assert.That(RpcOk(start), Is.True, (string)start["result"]["error"]);
		Assert.That((string)start["result"]["host_error"] ?? string.Empty, Does.Contain("UserCameras_MGR null"));

		JObject prog = Progress(api, (string)start["result"]["job_id"]);
		Assert.That((bool)prog["result"]["done"], Is.True);
		Assert.That((bool)prog["result"]["success"], Is.False);
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("obs_dump"));

		string neu = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName);
		if (Directory.Exists(neu))
			Assert.That(Directory.GetFiles(neu, "obs_*.png", SearchOption.AllDirectories).Length, Is.EqualTo(0),
				"no fake or partial observation PNG");
	}

	[Test]
	public void ObsCap_IsSixLiveViews() {
		Assert.That(NeuMatExObsWriter.Cap, Is.EqualTo(6));
		Assert.That(NeuMatExObsWriter.Cap, Is.EqualTo(NeuMatExViewRtCapture.LiveViewCap));
	}

	static bool RpcOk(JObject env) => env["error"] == null || env["error"].Type == JTokenType.Null;

	[Test]
	public void Source_DumpRunsAfterBindAndFailsAtObsDump() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("ApplyHostFail(job, false, obsDumpMvpError, \"obs_dump\")"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
	}
}
