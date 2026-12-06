using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-54: extract persists its bind-only manifest after capture, consult, and worker accept, and before
// the observation dump and LMRM. In EditMode the dump refuses (no live UserCameras_MGR), so the manifest is the
// only artifact. Nothing here sets Success or InferComplete.
public sealed class NeuMatExExtractBindOrderContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-bindorder-" + Guid.NewGuid().ToString("N"));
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

	[Test]
	public void ExtractWithProject_BindManifestWrittenBeforeDump_FlagsFalse() {
		NeuMatExProjectContext.SetLastSpz(spz);
		JObject env = StartExtract(new NeuMatExJobApi());
		Assert.That((bool)env["result"]["success"], Is.True, (string)env["result"]["error"]);

		string manifestPath = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName, "extract_mvp_bind.json");
		Assert.That(File.Exists(manifestPath), Is.True, "bind-only manifest lands before the dump refuses");
		JObject m = JObject.Parse(File.ReadAllText(manifestPath));
		Assert.That((bool)m["success"], Is.False);
		Assert.That((bool)m["inference_complete"], Is.False);

		// The dump runs after the bind, so the job still stops there in EditMode.
		Assert.That((string)env["result"]["host_error"] ?? string.Empty, Does.Contain("UserCameras_MGR null"));
		Assert.That((bool)env["result"]["host_ok"], Is.False);
	}

	[Test]
	public void ExtractWithoutProject_WritesNoManifest() {
		JObject env = StartExtract(new NeuMatExJobApi());
		Assert.That((bool)env["result"]["success"], Is.True, (string)env["result"]["error"]);
		Assert.That(Directory.Exists(Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName)), Is.False);
	}

	[Test]
	public void Source_BindPersistsBeforeDump() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		int bind = src.IndexOf("BindLockManifest(job, \"extract_bind\")", StringComparison.Ordinal);
		int dump = src.IndexOf("NeuMatExObsWriter.TryDumpForJob(", StringComparison.Ordinal);
		Assert.That(bind, Is.GreaterThan(0));
		Assert.That(dump, Is.GreaterThan(bind), "bind manifest is written before the dump");
	}
}
