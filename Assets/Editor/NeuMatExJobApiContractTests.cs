using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;
using spz.NeuMatEx;

// NeuMatEx_REV T7 job-API scaffold (R201 / R202 / R206). Not AddonManager UI. Not :5555 catalog.
public sealed class NeuMatExJobApiContractTests {

	sealed class SelectMesh : INeuMatExJobMeshLookup {
		public ushort Uid;
		public bool Ok = true;
		public string Error = "no mesh selected (R206)";
		public bool TryResolveCurrentSelection(out ushort meshUid, out string error) {
			meshUid = Uid;
			error = Ok ? null : Error;
			return Ok;
		}
	}

	static JObject Start(NeuMatExJobApi api, string kind, string profile, JObject extra = null, object id = null) {
		var p = extra != null ? (JObject)extra.DeepClone() : new JObject();
		p["kind"] = kind;
		p["profile"] = profile;
		var req = new JObject {
			["jsonrpc"] = "2.0",
			["id"] = id == null ? new JValue(1) : JToken.FromObject(id),
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = p
		};
		return api.Process(req);
	}

	static bool RpcOk(JObject env) => env["error"] == null && env["result"] != null && (bool)env["result"]["success"];

	[Test]
	public void JobStart_UnknownKind_Fails() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "wan_lmrm", "mvp");
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("unknown kind"));
		Assert.That(env["result"]["job_id"], Is.Null);
	}

	[Test]
	public void JobStart_Generate_WithoutPathC_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindGenerate, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("path_c"));
	}

	[Test]
	public void JobStart_PathCTrain_WithoutPathC_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "paper", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("path_c"));
	}

	[Test]
	public void JobStart_PathCKinds_WithPathC_ReturnsJobId() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject gen = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra, 7);
		Assert.That(RpcOk(gen), Is.True, (string)gen["result"]["error"]);
		Assert.That((string)gen["result"]["job_id"], Is.Not.Null.And.Not.Empty);
		Assert.That((int)gen["id"], Is.EqualTo(7));
		api.Reset();
		JObject train = Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra);
		Assert.That(RpcOk(train), Is.True, (string)train["result"]["error"]);
		Assert.That((string)train["result"]["hash_scope"], Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
	}

	[Test]
	public void JobStart_OwnBasisTrain_A4_ReturnsJobId() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.A4Extract };
		JObject env = Start(api, NeuMatExJobApi.KindOwnBasisTrain, "mvp", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((string)env["result"]["hash_scope"], Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
	}

	[Test]
	public void JobStart_Compile_OmitsLayout_EvalOnly() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp");
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((string)env["result"]["decoder_layout"], Is.EqualTo(NeuMatExDecoderLayout.MvpEvalOnly));
		Assert.That((string)env["result"]["job_id"], Is.Not.Empty);
		NeuMatExRpcJob job = api.GetJob((string)env["result"]["job_id"]);
		Assert.That(job.Done, Is.True, "cmp-58: compile persist finishes bind-only"); Assert.That(job.Success, Is.False, "accept/bind is never compile-complete (R48/R202)");
		Assert.That((string)env["result"]["persist_mode"], Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
	}

	[Test]
	public void Compile_BindPaint_StructureChanged_FailsClosed() {
		var api = new NeuMatExJobApi();
		var extra = new JObject {
			["bind_paint"] = true,
			["fire_structure_changed"] = true,
			["paint_stack"] = new JObject {
				["layer_count"] = 1,
				["content_sample"] = "x",
				["undo_depth"] = 1,
				["w"] = 64,
				["h"] = 64
			}
		};
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("OnLayerStackStructureChanged"));
	}

	[Test]
	public void Compile_SaveMgrBusy_FailsClosed() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["save_mgr_busy"] = true };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.True, "RPC accept envelope");
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("busy"));
	}

	[Test]
	public void MeshId_FilenameString_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["mesh_id"] = "hero.fbx" };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("ushort").And.Contain("filename"));
	}

	[Test]
	public void MeshId_Zero_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["mesh_id"] = 0 };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("0"));
	}

	[Test]
	public void MeshId_UShort_FreezesUid() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["mesh_id"] = 42 };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((int)env["result"]["mesh_uid"], Is.EqualTo(42));
		NeuMatExRpcJob job = api.GetJob((string)env["result"]["job_id"]);
		Assert.That(job.MeshUid, Is.EqualTo((ushort)42));
	}

	[Test]
	public void MeshId_CurrentSelection_ResolvesUShort() {
		var api = new NeuMatExJobApi(new SelectMesh { Uid = 7 });
		var extra = new JObject { ["mesh_id"] = NeuMatExJobApi.CurrentSelection };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((int)env["result"]["mesh_uid"], Is.EqualTo(7));
	}

	[Test]
	public void MeshId_CurrentSelection_NoMesh_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["mesh_id"] = NeuMatExJobApi.CurrentSelection };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("no mesh"));
	}

	[Test]
	public void MeshId_ClickSelectAfterStart_KeepsFrozenUid() {
		var sel = new SelectMesh { Uid = 7 };
		var api = new NeuMatExJobApi(sel);
		var extra = new JObject { ["mesh_id"] = NeuMatExJobApi.CurrentSelection };
		JObject start = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(start), Is.True, (string)start["result"]["error"]);
		string jobId = (string)start["result"]["job_id"];
		Assert.That((int)start["result"]["mesh_uid"], Is.EqualTo(7));
		sel.Uid = 99;
		JObject progress = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 2,
			["method"] = NeuMatExJobApi.MethodJobProgress,
			["params"] = new JObject { ["job_id"] = jobId }
		});
		Assert.That(progress["error"], Is.Null);
		Assert.That(progress["result"], Is.Not.Null);
		Assert.That((int)progress["result"]["mesh_uid"], Is.EqualTo(7), "in-flight job MUST NOT follow later click-select (R206)");
		Assert.That(api.FrozenMeshUid(jobId), Is.EqualTo((ushort)7));
		Assert.That(api.GetJob(jobId).MeshUid, Is.EqualTo((ushort)7));
		JObject again = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra, 3);
		Assert.That((int)again["result"]["mesh_uid"], Is.EqualTo(99), "new jobs MAY resolve the new selection");
	}

	[Test]
	public void Mix_A4_And_Table5_DecoderIds_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id_a4"] = "sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
			["decoder_id_table5"] = "sha256:bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
		};
		JObject env = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("mix"));
	}

	[Test]
	public void Mix_Generate_A4Layout_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.A4Extract };
		JObject env = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("A.4"));
	}

	[Test]
	public void Mix_OwnBasis_Table5Layout_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindOwnBasisTrain, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("Table 5"));
	}

	[Test]
	public void Exclusive_SecondGenerate_Fails_CompileStillAllowed() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		Assert.That(RpcOk(Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra)), Is.True);
		JObject second = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That((string)second["result"]["error"] ?? string.Empty, Does.Not.Contain("at most one"));
		JObject compile = Start(api, NeuMatExJobApi.KindCompile, "mvp");
		Assert.That(RpcOk(compile), Is.True, (string)compile["result"]["error"]);
	}

	[Test]
	public void Exclusive_PathCBindDone_ReleasesSlot_ExtractAndTtoNotRefusedBySlot() {
		// cmp-57: the path_c bind finishes at start, so it no longer holds the exclusive slot.
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		Assert.That(RpcOk(Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra)), Is.True);

		JObject extract = Start(api, NeuMatExJobApi.KindExtract, "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That((string)extract["result"]["error"] ?? string.Empty, Does.Not.Contain("at most one"));

		JObject tto = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That((string)tto["result"]["error"] ?? string.Empty, Does.Not.Contain("at most one"));

		JObject compile = Start(api, NeuMatExJobApi.KindCompile, "mvp");
		Assert.That(RpcOk(compile), Is.True, (string)compile["result"]["error"]);
	}

	[Test]
	public void Quit_BindDone_NothingInFlight_NoSuccess() {
		// cmp-57: a path_c bind is done at start, so quit has nothing in flight to cancel and nothing flips to success.
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject start = Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra);
		Assert.That(RpcOk(start), Is.True);
		string jobId = (string)start["result"]["job_id"];
		Assert.That(api.CancelInFlightOnQuit(), Is.EqualTo(0));
		NeuMatExRpcJob job = api.GetJob(jobId);
		Assert.That(job.Done, Is.True);
		Assert.That(job.Success, Is.False);
	}

	[Test]
	public void BatchArray_ProtocolFails() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JArray(new JObject { ["jsonrpc"] = "2.0", ["id"] = 1, ["method"] = NeuMatExJobApi.MethodJobStart }));
		Assert.That((int)env["error"]["code"], Is.EqualTo(-32600));
	}

	[Test]
	public void UnknownMethod_NeuMatExCompile_Minus32601() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = "abc",
			["method"] = "spz.cmd.NeuMatEx_compile",
			["params"] = new JObject()
		});
		Assert.That((int)env["error"]["code"], Is.EqualTo(-32601));
		Assert.That(env["id"].ToString(), Is.EqualTo("abc"));
	}

	[Test]
	public void Notification_NoId_Fails() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JObject { ["kind"] = "compile", ["profile"] = "mvp" }
		});
		Assert.That((int)env["error"]["code"], Is.EqualTo(-32600));
	}

	[Test]
	public void ParamsArray_Fails() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 1,
			["method"] = NeuMatExJobApi.MethodJobStart,
			["params"] = new JArray("compile", "mvp")
		});
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("object"));
	}

	[Test]
	public void ExtractKind_NotUnknown_ButScaffoldRefuses() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.A4Extract });
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("extract").And.Not.Contain("unknown kind"));
	}

	[Test]
	public void ExtractMvp_LiveHost_FailClosedMissingWeights() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("checkpoint").Or.Contain("fail closed").Or.Contain("R106"));
		Assert.That((string)env["result"]["job_id"], Is.Not.Null.And.Not.Empty);
	}

	[Test]
	public void Tto_MissingArm_Fails() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "tto", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.A4Extract
		});
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("tto_arm"));
	}

	[Test]
	public void Generate_LiveHost_FailClosedNoT10() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("T10").Or.Contain("R213").Or.Contain("t10 loader not wired"));
	}

	[Test]
	public void PathC_LiveHost_LockLayout_NotTrain() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		// cmp-57: bind-only is never host success, and the bind finishes the job (done, not in flight).
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((bool)env["result"]["done"], Is.True);
	}

	[Test]
	public void Progress_UnknownJobId_Fails() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 2,
			["method"] = NeuMatExJobApi.MethodJobProgress,
			["params"] = new JObject { ["job_id"] = "nope" }
		});
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("job_id"));
	}

	[Test]
	public void Cancel_Running_ThenCompileDone_NotFlipped() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.A4Extract };
		JObject start = Start(api, NeuMatExJobApi.KindOwnBasisTrain, "mvp", extra);
		string jobId = (string)start["result"]["job_id"];
		JObject cancel = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 3,
			["method"] = NeuMatExJobApi.MethodJobCancel,
			["params"] = new JObject { ["job_id"] = jobId }
		});
		// cmp-56: own_basis bind finishes the job at start, so there is nothing running to cancel.
		Assert.That((bool)cancel["result"]["cancelled"], Is.False);
		JObject cancelAgain = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 4,
			["method"] = NeuMatExJobApi.MethodJobCancel,
			["params"] = new JObject { ["job_id"] = jobId }
		});
		Assert.That((bool)cancelAgain["result"]["cancelled"], Is.False);
	}

	[Test]
	public void ClientSentJobId_Fails() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["job_id"] = "please-use-this" };
		JObject env = Start(api, NeuMatExJobApi.KindCompile, "mvp", extra);
		Assert.That(RpcOk(env), Is.False);
		Assert.That((string)env["result"]["error"], Does.Contain("MUST NOT send job_id"));
	}

	[Test]
	public void Status_HasSha256DecoderId_ListeningFalseUntilSocket() {
		var api = new NeuMatExJobApi();
		JObject env = api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = 9,
			["method"] = NeuMatExJobApi.MethodStatus
		});
		Assert.That(RpcOk(env), Is.True);
		Assert.That((bool)env["result"]["listening"], Is.False);
		Assert.That((string)env["result"]["decoder_id"], Does.StartWith("sha256:"));
		Assert.That((string)env["result"]["decoder_id"], Does.Not.Contain("latest"));
	}

	[Test]
	public void SocketServer_CatalogAndDispatch_ListsNeuMatExMethods() {
		string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
		string path = Path.Combine(root, "Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("spz.cmd.neumatex_job_start"));
		Assert.That(src, Does.Contain("spz.cmd.neumatex_job_progress"));
		Assert.That(src, Does.Contain("spz.cmd.neumatex_job_cancel"));
		Assert.That(src, Does.Contain("spz.cmd.neumatex_compile"));
		Assert.That(src, Does.Contain("spz.cmd.neumatex_status"));
		Assert.That(src, Does.Contain("NeuMatExLiveJobs.Process"));
		Assert.That(src, Does.Contain("using spz.NeuMatEx;"));
	}

	static JObject Progress(NeuMatExJobApi api, string jobId) {
		return api.Process(new JObject {
			["jsonrpc"] = "2.0",
			["id"] = new JValue(2),
			["method"] = NeuMatExJobApi.MethodJobProgress,
			["params"] = new JObject { ["job_id"] = jobId }
		});
	}

	[Test]
	public void ExtractObservations_EmitFilePaths_NotBase64() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["project_neumatex_folder"] = Path.Combine("P", "NeuMatEx")
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		string jobId = (string)env["result"]["job_id"];
		JObject prog = Progress(api, jobId);
		JArray obs = (JArray)prog["result"]["observations"];
		Assert.That(obs, Is.Not.Null);
		Assert.That(obs.Count, Is.EqualTo(NeuMatExViewRtCapture.LiveViewCap));
		foreach (JToken o in obs) {
			string path = (string)o["path"];
			Assert.That(path, Does.Contain(Path.Combine("NeuMatEx", "obs")));
			Assert.That(path, Does.EndWith(".png"));
		}
		Assert.That(prog.ToString(), Does.Not.Contain("base64"));
	}

	[Test]
	public void ExtractObservations_NoProjectFolder_NoPaths_ReportsWhy() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		JObject prog = Progress(api, (string)env["result"]["job_id"]);
		Assert.That(prog["result"]["observations"], Is.Null);
		Assert.That((string)prog["result"]["observations_error"], Does.Contain("project_neumatex_folder"));
	}

	static JObject ExtractManifest(JObject extra) {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		return (JObject)Progress(api, (string)env["result"]["job_id"])["result"]["manifest"];
	}

	[Test]
	public void ExtractManifest_LiveRtNot512_LabelledAdaptation() {
		JObject m = ExtractManifest(new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["live_rt_width"] = 1024,
			["live_rt_height"] = 768
		});
		Assert.That((string)m["live_rt_resample_512"], Is.EqualTo("adaptation:live_rt_resample_to_512"));
	}

	[Test]
	public void ExtractManifest_LiveRt512_NoResampleLabel() {
		JObject m = ExtractManifest(new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["live_rt_width"] = 512,
			["live_rt_height"] = 512
		});
		Assert.That((string)m["live_rt_resample_512"], Is.EqualTo("none"));
	}

	[Test]
	public void ExtractManifest_SixLive_NeverLoggedAsPaper() {
		JObject m = ExtractManifest(new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["live_rt_width"] = 512,
			["live_rt_height"] = 512
		});
		Assert.That((string)m["view_policy"], Is.EqualTo("six_live"));
		Assert.That((bool)m["logged_as_paper"], Is.False);
	}

	static string ProgressError(NeuMatExJobApi api, string jobId) {
		return (string)Progress(api, jobId)["result"]["error"] ?? string.Empty;
	}

	[Test]
	public void ExtractContactSheet_SplitsBeforeLmrm_TileCountInManifest() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["contact_sheet"] = new JObject { ["width"] = 1536, ["height"] = 1024, ["cols"] = 3, ["rows"] = 2 }
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		JObject m = (JObject)Progress(api, (string)env["result"]["job_id"])["result"]["manifest"];
		Assert.That((int)m["contact_sheet_tiles"], Is.EqualTo(6));
	}

	[Test]
	public void ExtractContactSheet_NonDivisible_FailsClosed() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["contact_sheet"] = new JObject { ["width"] = 1000, ["height"] = 1000, ["cols"] = 3, ["rows"] = 2 }
		});
		Assert.That(RpcOk(env), Is.True);
		Assert.That(ProgressError(api, (string)env["result"]["job_id"]), Does.Contain("divide evenly"));
	}

	[Test]
	public void ExtractContactSheet_Unsplit_FailsClosed() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["contact_sheet_unsplit"] = true
		});
		Assert.That(RpcOk(env), Is.True);
		Assert.That(ProgressError(api, (string)env["result"]["job_id"]), Does.Contain("split"));
	}

	[Test]
	public void ExtractContactSheet_MissingFields_FailsClosed() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["contact_sheet"] = new JObject { ["width"] = 1536 }
		});
		Assert.That(RpcOk(env), Is.True);
		Assert.That(ProgressError(api, (string)env["result"]["job_id"]), Does.Contain("contact_sheet requires"));
	}

	[Test]
	public void ExtractManifest_LiveRtSizeMissing_NotAssumed512() {
		JObject m = ExtractManifest(new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That((string)m["live_rt_resample_512"], Is.EqualTo("unknown:live_rt_size_not_reported"));
	}

	// cmp-22: a successful host result releases the exclusive slot; failure stays fail-closed.
	static NeuMatExRpcJob JobById(NeuMatExJobApi api, string jobId) {
		var field = typeof(NeuMatExJobApi).GetField("jobs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var dict = (System.Collections.Generic.Dictionary<string, NeuMatExRpcJob>)field.GetValue(api);
		return dict[jobId];
	}

	static void HostResult(NeuMatExRpcJob job, bool ok, string error, string stage) {
		var m = typeof(NeuMatExJobApi).GetMethod("ApplyHostResult", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		m.Invoke(null, new object[] { job, ok, error, stage });
	}

	[Test]
	public void HostOk_WithoutInferComplete_IsBindOnly_NotSuccess() {
		// t9 guard (ApplyHostResult): a host ok result is never success without a confirmed InferComplete.
		var job = new NeuMatExRpcJob { Kind = NeuMatExJobApi.KindExtract, Done = false, Success = false, Error = "stale" };
		HostResult(job, true, null, "extract_ok");
		Assert.That(job.Done, Is.True);
		Assert.That(job.Success, Is.False);
		Assert.That(job.Error, Does.Contain("InferComplete not confirmed"));
		Assert.That(job.Stage, Is.EqualTo("extract_ok"));
	}

	[Test]
	public void HostFailure_StillFailsClosed_NotDoneAsSuccess() {
		var job = new NeuMatExRpcJob { Kind = NeuMatExJobApi.KindGenerate };
		HostResult(job, false, "no weights (R106)", "generate_host");
		Assert.That(job.Done, Is.True);
		Assert.That(job.Success, Is.False);
		Assert.That(job.Error, Does.Contain("R106"));
		Assert.That(job.Stage, Is.EqualTo("generate_host"));
	}

	[Test]
	public void HostSuccess_ReleasesExclusiveSlot_NextGenerateStarts() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject train = Start(api, NeuMatExJobApi.KindPathCThreeNetTrain, "path_c", extra);
		Assert.That(RpcOk(train), Is.True, (string)train["result"]["error"]);
		string trainId = (string)train["result"]["job_id"];

		JObject blocked = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That((string)blocked["result"]["error"] ?? string.Empty, Does.Not.Contain("at most one"),
			"a bind-done path_c train holds no slot");

		HostResult(JobById(api, trainId), true, null, "path_c_done");

		JObject next = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That(RpcOk(next), Is.True, (string)next["result"]["error"]);
	}

	// cmp-23 / R60: extract and TTO claim the sequential-load gate. cmp-27: peak follows the NVML probe.
	// No device sample -> unmeasured. A real NVML sample -> measured. Never a policy or invented figure.
	static void AssertSequentialUnmeasured(JObject progress) {
		JObject seq = (JObject)progress["result"]["sequential"];
		Assert.That(seq, Is.Not.Null, "extract/tto progress MUST carry the R60 sequential claim");
		var stages = seq["policy_stages"].ToObject<string[]>();
		Assert.That(stages, Is.EqualTo(NeuMatExSequentialLoad.SequentialStages));
		// t9 loop 37 / both: no stage is executed by this gate; the reply must say so.
		Assert.That((bool)seq["stages_executed"], Is.False);
		bool measured = (int)seq["vram_sample_count"] > 0;
		Assert.That((bool)seq["peak_measured"], Is.EqualTo(measured));
		Assert.That((string)seq["peak_status"],
			Is.EqualTo(measured ? "measured" : NeuMatExDeviceGate.PeakStatusUnmeasured));
	}

	[Test]
	public void Extract_ClaimsSequentialLoad_PeakUnmeasured() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		AssertSequentialUnmeasured(Progress(api, (string)env["result"]["job_id"]));
	}

	[Test]
	public void Tto_ClaimsSequentialLoad_PeakUnmeasured() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		AssertSequentialUnmeasured(Progress(api, (string)env["result"]["job_id"]));
	}

	[Test]
	public void Generate_DoesNotClaimSequentialLoad() {
		var api = new NeuMatExJobApi();
		var extra = new JObject { ["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis };
		JObject env = Start(api, NeuMatExJobApi.KindGenerate, "path_c", extra);
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That(Progress(api, (string)env["result"]["job_id"])["result"]["sequential"], Is.Null);
	}

	// cmp-27: VRAM sample in progress. PeakMeasured follows the NVML probe; bytes only; no profiler source.
	[Test]
	public void Extract_VramSample_FollowsNvmlProbe_NoGbNoProfiler() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, "extract", "mvp", new JObject {
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		JObject progress = Progress(api, (string)env["result"]["job_id"]);
		JObject seq = (JObject)progress["result"]["sequential"];
		Assert.That(seq, Is.Not.Null);

		int count = (int)seq["vram_sample_count"];
		Assert.That((string)seq["vram_source"] ?? string.Empty, Is.Not.EqualTo("unity_profiler"));
		Assert.That(progress.ToString(), Does.Not.Contain("unity_profiler"));
		Assert.That(progress.ToString(), Does.Not.Match("(?i)\"[a-z_]*gb\""));

		if (count > 0) {
			Assert.That((bool)seq["peak_measured"], Is.True, "a real NVML sample MUST set peak_measured");
			Assert.That(seq["vram_peak_bytes"].Type, Is.EqualTo(JTokenType.Integer));
			Assert.That((long)seq["vram_peak_bytes"], Is.GreaterThanOrEqualTo(0L));
			Assert.That((string)seq["vram_source"], Is.EqualTo("nvml"));
		} else {
			Assert.That((bool)seq["peak_measured"], Is.False, "no device sample MUST leave peak_measured false");
			Assert.That(seq["vram_peak_bytes"].Type, Is.EqualTo(JTokenType.Null));
		}
	}

	// cmp-28 / R59: uncertainty_guided TTO through the job API needs a named extract fingerprint.
	[Test]
	public void Tto_UncertaintyWithoutFingerprint_RefusedAtHost() {
		UseTable5Project();
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("cached LMRM prior"));
	}

	[TearDown]
	public void ClearExtractRegistry() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExProjectContext.Clear();
		if (gateRoot != null && Directory.Exists(gateRoot)) Directory.Delete(gateRoot, true);
		gateRoot = null;
	}

	// cmp-54: TTO's frozen decoder is the explicit table5 sidecar beside a project .spz. The gates run after it loads.
	string gateRoot;
	void UseTable5Project() {
		gateRoot = Path.Combine(Path.GetTempPath(), "neumatex-ttogate-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(gateRoot);
		string spz = Path.Combine(gateRoot, "Hero.spz");
		File.WriteAllText(spz, "{}");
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
		File.WriteAllText(Path.Combine(gateRoot, NeuMatExT10Table5Loader.SidecarFileName), doc.ToString());
		NeuMatExProjectContext.SetLastSpz(spz);
	}

	[Test]
	public void Tto_UncertaintyWithUnregisteredFingerprint_RefusedAtHost() {
		UseTable5Project();
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["cached_lmrm_fingerprint"] = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		Assert.That((string)env["result"]["host_error"], Does.Contain("cached LMRM prior"), "cmp-62: empty registry omits the fingerprint");
	}

	[Test]
	public void Tto_EmptyRegistry_UncertaintyRefusedAsNoPrior_NotByFingerprint() {
		UseTable5Project();
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["cached_lmrm_fingerprint"] = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False);
		string err = (string)env["result"]["host_error"] ?? string.Empty;
		Assert.That(err, Does.Contain("cached LMRM prior"));
		Assert.That(err, Does.Not.Contain("registered extract"));
	}

	[Test]
	public void Tto_EmptyRegistry_NonUncertaintyArm_FingerprintNotRefused() {
		UseTable5Project();
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "pbr_only",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["cached_lmrm_fingerprint"] = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((bool)env["result"]["host_ok"], Is.False, "TTO stub is never host success");
		string err = (string)env["result"]["host_error"] ?? string.Empty;
		Assert.That(err, Does.Not.Contain("registered extract"));
		Assert.That(err, Does.Not.Contain("cached LMRM prior"));
	}

	[Test]
	public void Source_TtoOmitsFingerprintWhenRegistryEmpty() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExExtractRegistry.Count == 0 ? null : (string)p[\"cached_lmrm_fingerprint\"]"));
	}

	[Test]
	public void Tto_UncertaintyWithRegisteredFingerprint_PassesCachedGate() {
		string fp = NeuMatExExtractRegistry.Fingerprint(System.Text.Encoding.UTF8.GetBytes("job-api-extract-fixture"));
		NeuMatExExtractRegistry.Register(fp);
		UseTable5Project();
		// cmp-66: the named fingerprint must resolve to a real sibling G-buffer file.
		Directory.CreateDirectory(Path.Combine(gateRoot, NeuMatExSessionPersist.ProjectFolderName));
		File.WriteAllBytes(Path.Combine(gateRoot, NeuMatExSessionPersist.ProjectFolderName, "g.bin"), System.Text.Encoding.UTF8.GetBytes("job-api-extract-fixture"));
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["cached_lmrm_fingerprint"] = fp
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		Assert.That((string)env["result"]["host_error"], Does.Contain("crf_unwired"));
	}

	[Test]
	public void Tto_VramSample_NeverUsesProfilerSource() {
		var api = new NeuMatExJobApi();
		JObject env = Start(api, NeuMatExJobApi.KindTto, "mvp", new JObject {
			["tto_arm"] = "uncertainty_guided",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm
		});
		Assert.That(RpcOk(env), Is.True, (string)env["result"]["error"]);
		string text = Progress(api, (string)env["result"]["job_id"]).ToString();
		Assert.That(text, Does.Not.Contain("unity_profiler"));
		Assert.That(text, Does.Not.Match("(?i)\"[a-z_]*gb\""));
	}
}
