using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53: extract reads a worker extract manifest (sibling NeuMatEx/extract_worker_mvp.json or the rpc
// worker_extract_json). Acceptance registers verified outputs, then the existing fail-closed LMRM path still runs.
// No file means nothing to accept. Nothing here sets InferComplete or Success.
public sealed class NeuMatExWorkerExtractJobWiringContractTests {

	string root;
	string spz;
	string folder;
	byte[] outA;
	byte[] outB;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-wire-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		folder = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName);
		Directory.CreateDirectory(folder);
		outA = Encoding.ASCII.GetBytes("wired-output-a");
		outB = Encoding.ASCII.GetBytes("wired-output-b");
		File.WriteAllBytes(Path.Combine(folder, "a.bin"), outA);
		File.WriteAllBytes(Path.Combine(folder, "b.bin"), outB);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject Manifest(string workerKind = NeuMatExWorkerExtract.KindCuda, string outName = "a.bin", string fp = null) => new JObject {
		["schema"] = NeuMatExWorkerExtract.Schema,
		["worker_kind"] = workerKind,
		["profile"] = NeuMatExWorkerExtract.ProfileMvp,
		["view_count"] = NeuMatExWorkerExtract.ViewCount,
		["decoder_id"] = "sha256:" + new string('e', 64),
		["outputs"] = new JArray {
			new JObject { ["name"] = outName, ["fingerprint"] = fp ?? NeuMatExExtractRegistry.Fingerprint(
				outName == "b.bin" ? Encoding.ASCII.GetBytes("wired-output-b") : Encoding.ASCII.GetBytes("wired-output-a")) }
		}
	};

	static JObject StartExtract(NeuMatExJobApi api, JObject extra = null) {
		var p = new JObject {
			["kind"] = NeuMatExJobApi.KindExtract,
			["profile"] = "mvp",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		};
		if (extra != null) foreach (var kv in extra) p[kv.Key] = kv.Value;
		return api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(1),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = p
		});
	}

	static bool Registered(byte[] b) => NeuMatExExtractRegistry.IsRegistered(NeuMatExExtractRegistry.Fingerprint(b));

	// cmp-63: accept runs only after the live observation dump, so in EditMode (no UserCameras_MGR) the job fails at
	// obs_dump first. Acceptance logic itself is tested directly against TryAcceptForProject.
	[Test]
	public void SiblingManifestValid_DirectAccept_RegistersOutputs() {
		File.WriteAllText(Path.Combine(folder, NeuMatExWorkerExtract.ManifestFileName), Manifest().ToString());
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(spz, null, out string err), Is.True, err);
		Assert.That(Registered(outA), Is.True, "verified worker output must register");
	}

	[Test]
	public void Job_NoLiveDump_FailsAtObsDump_BeforeAccept_NothingRegistered() {
		NeuMatExProjectContext.SetLastSpz(spz);
		File.WriteAllText(Path.Combine(folder, NeuMatExWorkerExtract.ManifestFileName), Manifest().ToString());
		var api = new NeuMatExJobApi();
		JObject env = StartExtract(api);
		Assert.That((string)env["result"]["host_error"] ?? string.Empty, Does.Contain("UserCameras_MGR null"));
		Assert.That(Registered(outA), Is.False, "accept never runs before the views exist");
		JObject prog = api.Process(new JObject {
			["jsonrpc"] = "2.0", ["id"] = new JValue(2),
			["method"] = NeuMatExJobApi.MethodJobProgress,
			["params"] = new JObject { ["job_id"] = (string)env["result"]["job_id"] }
		});
		Assert.That((string)prog["result"]["stage"], Is.EqualTo("obs_dump"));
		Assert.That(File.Exists(Path.Combine(folder, "worker_views_mvp.json")), Is.False, "no worker_views without dumped views");
	}

	[Test]
	public void NoSiblingManifest_DirectAccept_Refuses_NothingRegistered() {
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(spz, null, out string err), Is.True, err);
		Assert.That(Registered(outA), Is.False);
	}

	[Test]
	public void HostSelfSibling_IsRefused_RegistersNothing() {
		File.WriteAllText(Path.Combine(folder, NeuMatExWorkerExtract.ManifestFileName),
			Manifest(NeuMatExWorkerExtract.KindHostSelf).ToString());
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(spz, null, out string err), Is.False);
		Assert.That(err, Does.Contain("worker extract refused"));
		Assert.That(err, Does.Contain("host_csharp_self"));
		Assert.That(Registered(outA), Is.False);
	}

	[Test]
	public void RpcWorkerJson_WithoutProject_IsRefused() {
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(null, Manifest().ToString(), out string err), Is.False);
		Assert.That(err, Does.Contain("needs a project .spz folder"));
		Assert.That(Registered(outA), Is.False);
	}

	[Test]
	public void RpcWorkerJson_WithProject_IsAccepted() {
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(spz, Manifest().ToString(), out string err), Is.True, err);
		Assert.That(Registered(outA), Is.True);
	}

	[Test]
	public void HashMismatchSibling_RegistersNothing_EvenGoodSibling() {
		JObject m = Manifest();
		((JArray)m["outputs"]).Add(new JObject {
			["name"] = "b.bin",
			["fingerprint"] = "sha256:" + new string('0', 64)
		});
		Assert.That(NeuMatExWorkerExtract.TryAcceptForProject(spz, m.ToString(), out string err), Is.False);
		Assert.That(err, Does.Contain("nothing registered"));
		Assert.That(Registered(outA), Is.False, "a good sibling must not register when another output fails");
	}

	[Test]
	public void Source_JobApiExtract_CallsAcceptAndNeverSetsInference() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExWorkerExtract.TryAcceptForProject(NeuMatExProjectContext.LastSpzPath"));
		// cmp-63: the worker delivery helper runs after the dump in both extract branches.
		int dump = src.IndexOf("TryDumpForJob(", System.StringComparison.Ordinal);
		int deliver = src.IndexOf("TryWorkerDeliveryAfterDump(job, p", System.StringComparison.Ordinal);
		Assert.That(dump, Is.GreaterThan(0));
		Assert.That(deliver, Is.GreaterThan(dump), "accept and worker_views come after the live dump");
		string worker = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExWorkerExtract.cs"));
		Assert.That(worker, Does.Not.Contain("InferComplete = true"));
		Assert.That(worker, Does.Not.Contain("Success = true"));
	}
}
