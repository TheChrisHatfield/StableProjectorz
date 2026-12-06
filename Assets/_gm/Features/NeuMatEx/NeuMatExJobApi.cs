using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T7 job-API scaffold (R4, R201 names, R202 payloads, R206 mesh_id).
//
// JSON-RPC 2.0 shaped, waiter-free (same contract as Addon_SocketServer.ProcessRequestDirect):
// job_start returns job_id immediately and MUST NOT occupy a 10 s socket wait.
// Method names are Ordinal / case-sensitive spz.cmd.neumatex_* (R201). This class is the
// handler. Addon_SocketServer routes spz.cmd.neumatex_* (TCP + ProcessRequestDirect) and
// lists the five methods in get_api_capabilities. extract/tto/generate/path_c attach
// T5/T8/T6/T11/T10 fail-closed hosts (no Wan/DiT/500k train).
//
// mesh_id is the host ushort unique_id (1–65535) or the literal current_selection.
// MUST NOT treat a filename string as mesh_id. MUST NOT invent {mesh_file}_{hash8}.json
// persist paths in this scaffold (session-only job registry; NeuMatEx/ save/load is OPEN).
//
// NEVER mix A.4 (a4_extract / a4_three_net) and Table 5 (table5_trm_basis / table5_three_net)
// decoder_ids or layouts on one job.

namespace spz.NeuMatEx {

public sealed class NeuMatExRpcJob {
	public string JobId;
	public string Kind;
	public string Profile;
	public string Stage;
	public string DecoderLayout = string.Empty;
	public string HashScope = string.Empty;
	public ushort? MeshUid;
	public bool Exclusive;
	public bool Done;
	public bool Success;
	public bool Cancelled;
	public string Error = string.Empty;
	public double Fraction;
	public string PersistMode = string.Empty;
	// R206: observations are file paths under project NeuMatEx/obs/, never inline base64.
	public readonly List<string> ObsPaths = new List<string>();
	public string ObsError = string.Empty;
	// Manifest fields for extract (R85/R86/R206): live RT -> 512 resample is adaptation; six_live is never paper 17+6.
	public string ViewPolicy = string.Empty;
	public string ResampleLabel = string.Empty;
	public int ContactSheetTiles;
	// cmp-23 / R60: extract and TTO claim the sequential-load gate. Peak stays unmeasured (no invented GB).
	public string[] SequentialStages = Array.Empty<string>();
	public bool PeakMeasured;
	public string PeakStatus = string.Empty;
	// cmp-27: device-wide NVML samples taken on progress (bytes only). Max over samples; null until a real read.
	public long? VramPeakBytes;
	public string VramSource = string.Empty;
	public int VramSampleCount;
}

/// <summary>Optional host: resolve current_selection to frozen ushort unique_id (R206).</summary>
public interface INeuMatExJobMeshLookup {
	bool TryResolveCurrentSelection(out ushort meshUid, out string error);
}

public sealed class NeuMatExJobApi {
	public const string MethodStatus = "spz.cmd.neumatex_status";
	public const string MethodCompile = "spz.cmd.neumatex_compile";
	public const string MethodJobStart = "spz.cmd.neumatex_job_start";
	public const string MethodJobProgress = "spz.cmd.neumatex_job_progress";
	public const string MethodJobCancel = "spz.cmd.neumatex_job_cancel";

	public const string KindCompile = "compile";
	public const string KindOwnBasisTrain = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain;
	public const string KindPathCThreeNetTrain = NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain;
	public const string KindGenerate = NeuMatExGenerate.KindGenerate;
	public const string KindExtract = "extract";
	public const string KindTto = "tto";

	public const string CurrentSelection = "current_selection";

	readonly Dictionary<string, NeuMatExRpcJob> jobs = new Dictionary<string, NeuMatExRpcJob>(StringComparer.Ordinal);
	string exclusiveJobId;
	readonly INeuMatExJobMeshLookup meshLookup;

	public NeuMatExJobApi(INeuMatExJobMeshLookup meshLookup = null) {
		this.meshLookup = meshLookup;
	}

	public void Reset() {
		jobs.Clear();
		exclusiveJobId = null;
	}

	/// <summary>Player/Editor quit: cancel in-flight extract/TTO; do not leave a half NeuMatEx/ write (R206/R112).</summary>
	public int CancelInFlightOnQuit() {
		int n = 0;
		foreach (NeuMatExRpcJob job in jobs.Values) {
			if (job == null || job.Done)
				continue;
			job.Cancelled = true;
			job.Done = true;
			job.Success = false;
			job.Stage = "error";
			job.Error = "cancelled on quit (R206)";
			n++;
		}
		exclusiveJobId = null;
		return n;
	}

	public NeuMatExRpcJob GetJob(string jobId) {
		if (string.IsNullOrEmpty(jobId) || !jobs.TryGetValue(jobId, out NeuMatExRpcJob job))
			return null;
		return job;
	}

	/// <summary>
	/// Waiter-free JSON-RPC 2.0 entry (R202 / R206 ProcessRequestDirect).
	/// Notifications (no id) and JSON-RPC batches fail closed.
	/// </summary>
	public JObject Process(JToken request) {
		if (request == null || request.Type == JTokenType.Null)
			return ProtocolError(null, -32600, "Invalid Request");
		if (request.Type == JTokenType.Array)
			return ProtocolError(null, -32600, "JSON-RPC batch arrays MUST fail (R202)");
		if (!(request is JObject obj))
			return ProtocolError(null, -32600, "Invalid Request");

		JToken idTok = obj["id"];
		if (idTok == null || idTok.Type == JTokenType.Null)
			return ProtocolError(null, -32600, "NeuMatEx notifications (no id) MUST fail (R202)");

		string jsonrpc = (string)obj["jsonrpc"];
		if (!string.Equals(jsonrpc, "2.0", StringComparison.Ordinal))
			return ProtocolError(idTok, -32600, "jsonrpc MUST be 2.0 (R202)");

		string method = (string)obj["method"];
		if (string.IsNullOrEmpty(method))
			return ProtocolError(idTok, -32600, "Invalid Request");

		if (!method.StartsWith("spz.cmd.neumatex_", StringComparison.Ordinal))
			return ProtocolError(idTok, -32601, "Method not found: " + method);
		if (!string.Equals(method, MethodStatus, StringComparison.Ordinal) &&
		    !string.Equals(method, MethodCompile, StringComparison.Ordinal) &&
		    !string.Equals(method, MethodJobStart, StringComparison.Ordinal) &&
		    !string.Equals(method, MethodJobProgress, StringComparison.Ordinal) &&
		    !string.Equals(method, MethodJobCancel, StringComparison.Ordinal))
			return ProtocolError(idTok, -32601, "Method not found: " + method);

		JToken paramsTok = obj["params"];
		if (paramsTok != null && paramsTok.Type == JTokenType.Array)
			return Domain(idTok, false, "params MUST be a JSON object, not an array (R202)");
		JObject p = paramsTok as JObject ?? new JObject();

		if (string.Equals(method, MethodStatus, StringComparison.Ordinal))
			return HandleStatus(idTok);
		if (string.Equals(method, MethodCompile, StringComparison.Ordinal))
			return HandleCompileMethod(idTok, p);
		if (string.Equals(method, MethodJobProgress, StringComparison.Ordinal))
			return HandleProgress(idTok, p);
		if (string.Equals(method, MethodJobCancel, StringComparison.Ordinal))
			return HandleCancel(idTok, p);
		return HandleJobStart(idTok, p);
	}

	JObject HandleStatus(JToken id) {
		var decoder = new NeuMatExEvalDecoder(11);
		return Ok(id, new JObject {
			["success"] = true,
			["listening"] = false,
			["profile"] = "mvp",
			["decoder_id"] = decoder.DecoderId,
			["scaffold"] = true,
			["error"] = ""
		});
	}

	JObject HandleCompileMethod(JToken id, JObject p) {
		p["kind"] = KindCompile;
		if (p["profile"] == null || p["profile"].Type == JTokenType.Null)
			p["profile"] = "mvp";
		return HandleJobStart(id, p);
	}

	JObject HandleJobStart(JToken id, JObject p) {
		if (p["job_id"] != null && p["job_id"].Type != JTokenType.Null)
			return Domain(id, false, "Client MUST NOT send job_id (server assigns) (R202)");

		string kind = (string)p["kind"];
		string profile = (string)p["profile"];
		if (string.IsNullOrWhiteSpace(kind))
			return Domain(id, false, "kind is required (R202)");
		if (string.IsNullOrWhiteSpace(profile))
			return Domain(id, false, "profile is required (R202)");

		if (!IsScaffoldKind(kind))
			return Domain(id, false, "unknown kind '" + kind + "' (R202)");

		if (string.Equals(kind, KindTto, StringComparison.Ordinal) &&
		    string.IsNullOrWhiteSpace((string)p["tto_arm"]))
			return Domain(id, false, "tto_arm required (R202). MUST NOT default to uncertainty_guided.");

		if (IsPathCKind(kind) &&
		    !string.Equals(profile, NeuMatExPathCThreeNetTrain.ProfilePathC, StringComparison.Ordinal))
			return Domain(id, false, "kind=" + kind + " MUST set profile=path_c (R35/R202)");

		if (string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal) &&
		    string.Equals(profile, NeuMatExPathCThreeNetTrain.ProfilePathC, StringComparison.Ordinal))
			return Domain(id, false, "own_basis_train MUST NOT use profile=path_c (R208/R214)");

		if (string.Equals(kind, KindCompile, StringComparison.Ordinal) &&
		    string.Equals(profile, "paper", StringComparison.Ordinal))
			return Domain(id, false, "profile=paper MUST NOT load on an mvp_eval_only compile (R202)");

		string mixErr;
		if (!TryAcceptLayouts(kind, p, out string layout, out string hashScope, out mixErr))
			return Domain(id, false, mixErr);

		if (!TryReadMeshId(p, out ushort? meshUid, out string meshErr))
			return Domain(id, false, meshErr);

		bool exclusive = !string.Equals(kind, KindCompile, StringComparison.Ordinal);
		if (exclusive && ExclusiveSlotBusy())
			return Domain(id, false, "at most one extract/own_basis_train/tto/path_c_three_net_train/generate job at a time (R8/R202)");

		var job = new NeuMatExRpcJob {
			JobId = Guid.NewGuid().ToString("D"),
			Kind = kind,
			Profile = profile,
			DecoderLayout = layout,
			HashScope = hashScope,
			MeshUid = meshUid,
			Exclusive = exclusive,
			Stage = StageForKind(kind),
			Done = false,
			Success = false,
			Fraction = 0.0
		};
		jobs[job.JobId] = job;
		if (exclusive)
			exclusiveJobId = job.JobId;

		var accepted = new JObject {
			["success"] = true,
			["job_id"] = job.JobId,
			["stage"] = job.Stage,
			["decoder_layout"] = layout,
			["hash_scope"] = hashScope
		};
		if (meshUid.HasValue)
			accepted["mesh_uid"] = meshUid.Value;
		AttachFailClosedHost(job, p);
		if (!string.IsNullOrEmpty(job.PersistMode))
			accepted["persist_mode"] = job.PersistMode;
		if (job.Done && !job.Success) {
			accepted["host_ok"] = false;
			accepted["host_error"] = job.Error;
			accepted["done"] = true;
			if (job.Exclusive && string.Equals(exclusiveJobId, job.JobId, StringComparison.Ordinal))
				exclusiveJobId = null;
		} else {
			accepted["host_ok"] = true;
			accepted["done"] = job.Done;
		}
		return Ok(id, accepted);
	}

	void AttachFailClosedHost(NeuMatExRpcJob job, JObject p) { if (string.Equals(job.Kind, KindOwnBasisTrain, StringComparison.Ordinal) && !NeuMatExCheckpointProbe.TryConsultForOwnBasis(NeuMatExProjectContext.LastSpzPath, out string ckptOwnError)) { ApplyHostFail(job, false, ckptOwnError, "checkpoint"); return; } if (string.Equals(job.Kind, KindOwnBasisTrain, StringComparison.Ordinal)) { if (!TryPersistBindManifest(job, p, BindLockManifest(job, "own_basis_train").ToString(), "own_basis_train_" + (job.Profile ?? "mvp"), out string ownPersistErr)) { ApplyHostFail(job, false, ownPersistErr, "persist"); return; } ApplyBindOrInference(job, false, "bind", null); return; }
		try {
			if (string.Equals(job.Kind, KindCompile, StringComparison.Ordinal)) {
				// cmp-34: the project folder comes from the last .spz, never from RPC alone.
				NeuMatExSessionPersistResult persist = NeuMatExSessionPersist.Run(
					NeuMatExProjectContext.ApplyTo(
						NeuMatExSessionPersist.FromRpcParams(p), NeuMatExProjectContext.LastSpzPath));
				if (!persist.Ok) {
					ApplyHostFail(job, false, persist.Error, persist.Stage);
					return;
				}
				job.PersistMode = persist.PersistMode;
				job.Stage = persist.Stage;
				if (p["bind_paint"] != null && (bool)p["bind_paint"]) {
					NeuMatExPaintBindResult bind = NeuMatExPaintBind.Run(
						NeuMatExPaintBind.FromRpcParams(p));
					if (!bind.Ok) {
						ApplyHostFail(job, false, bind.Error, bind.Stage);
						return;
					}
					job.Stage = bind.Stage;
				}
				// cmp-58: compile persist is bind-only. Never a shader/HLSL compile success; InferComplete stays false.
				ApplyBindOrInference(job, false, job.Stage, null);
				return;
			}
			if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal)) {
				NeuMatExViewRtCaptureResult cap = NeuMatExViewRtCapture.Run(
					NeuMatExViewRtCapture.FromRpcParams(p, job.Profile));
				if (!cap.Ok) {
					ApplyHostFail(job, false, cap.Error, cap.Stage);
					return;
				}
				job.Stage = cap.Stage;
				TryEmitObsPaths(job, p, cap.ViewCount);
				job.ViewPolicy = (string)p["view_policy"] ?? NeuMatExLmrmExtract.ViewPolicySixLive;
				job.ResampleLabel = ResolveResampleLabel(p);
				if (!TryContactSheetSplit(job, p, cap.ViewCount, out string splitError)) {
					ApplyHostFail(job, false, splitError, "contact_sheet_split");
					return;
				}
			}
			if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal) ||
			    string.Equals(job.Kind, KindTto, StringComparison.Ordinal)) {
				if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal) && !NeuMatExCheckpointProbe.TryConsultForSpz(NeuMatExProjectContext.LastSpzPath, out string ckptError)) { ApplyHostFail(job, false, ckptError, "checkpoint"); return; } if (!TryClaimSequentialLoad(job, out string seqError)) {
					ApplyHostFail(job, false, seqError, "sequential_load");
					return;
				}
			}
			if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal) &&
			    string.Equals(job.Profile, "paper", StringComparison.Ordinal)) {
				if (!TryPersistBindManifest(job, p, BindLockManifest(job, "extract_bind").ToString(), "extract_" + (job.Profile ?? "mvp"), out string extractBindError)) { ApplyHostFail(job, false, extractBindError, "persist"); return; } if (!NeuMatExObsWriter.TryDumpForJob(NeuMatExProjectContext.LastSpzPath, job.JobId, NeuMatExViewRtCapture.FromRpcParams(p, job.Profile).EnabledViewCameraCount, out string obsDumpError)) { ApplyHostFail(job, false, obsDumpError, "obs_dump"); return; }
				if (!TryWorkerDeliveryAfterDump(job, p, NeuMatExViewRtCapture.FromRpcParams(p, job.Profile).EnabledViewCameraCount, out string workerDeliverErr, out string workerDeliverStage)) { ApplyHostFail(job, false, workerDeliverErr, workerDeliverStage); return; } var r = NeuMatExPaperLmrm.Run(new NeuMatExPaperLmrmJob {
					Kind = KindExtract,
					Profile = "paper",
					ViewPolicy = ((string)p["view_policy"]) ?? NeuMatExPaperLmrm.ViewPolicyPaper176,
					DecoderLayout = string.IsNullOrEmpty(job.DecoderLayout)
						? NeuMatExThreeNetBackend.DecoderLayout
						: job.DecoderLayout
				});
				if (!r.Ok) {
					ApplyHostFail(job, false, r.Error, r.Stage);
					return;
				}
				if (!TryPersistBindManifest(job, p, r.ManifestJson, "extract_" + (job.Profile ?? "mvp"), out string paperPersistErr)) {
					ApplyHostFail(job, false, paperPersistErr, "persist");
					return;
				}
				ApplyBindOrInference(job, r.InferenceRan, r.Stage, r.Error);
				return;
			}
			if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal)) {
				if (!TryPersistBindManifest(job, p, BindLockManifest(job, "extract_bind").ToString(), "extract_" + (job.Profile ?? "mvp"), out string extractBindMvpError)) { ApplyHostFail(job, false, extractBindMvpError, "persist"); return; } if (!NeuMatExObsWriter.TryDumpForJob(NeuMatExProjectContext.LastSpzPath, job.JobId, NeuMatExViewRtCapture.FromRpcParams(p, job.Profile).EnabledViewCameraCount, out string obsDumpMvpError)) { ApplyHostFail(job, false, obsDumpMvpError, "obs_dump"); return; }
				if (!TryWorkerDeliveryAfterDump(job, p, NeuMatExViewRtCapture.FromRpcParams(p, job.Profile).EnabledViewCameraCount, out string workerDeliverErr, out string workerDeliverStage)) { ApplyHostFail(job, false, workerDeliverErr, workerDeliverStage); return; } var r = NeuMatExLmrmExtract.Run(new NeuMatExLmrmJob {
					Kind = KindExtract,
					Profile = job.Profile,
					DecoderLayout = string.IsNullOrEmpty(job.DecoderLayout)
						? NeuMatExDecoderLayout.MvpLmrm
						: job.DecoderLayout,
					ViewPolicy = ((string)p["view_policy"]) ?? NeuMatExLmrmExtract.ViewPolicySixLive
				});
				if (!r.Ok) {
					ApplyHostFail(job, false, r.Error, r.Stage);
					return;
				}
				if (!TryPersistBindManifest(job, p, r.ManifestJson, "extract_" + (job.Profile ?? "mvp"), out string lmrmPersistErr)) {
					ApplyHostFail(job, false, lmrmPersistErr, "persist");
					return;
				}
				ApplyBindOrInference(job, r.InferComplete, r.Stage, r.Error);
				return;
			}
			if (string.Equals(job.Kind, KindTto, StringComparison.Ordinal)) {
				// cmp-62: an empty ExtractRegistry means no cached LMRM prior exists; the named fingerprint is omitted.
				string ttoCachedFingerprint = NeuMatExExtractRegistry.Count == 0 ? null : (string)p["cached_lmrm_fingerprint"];
				NeuMatExThreeNetBackend frozen = null;
				if (job.DecoderLayout == NeuMatExDecoderLayout.Table5TrmBasis)
					{ NeuMatExT10LoadResult ttoT10 = NeuMatExT10Table5Loader.TryLoadBeside(NeuMatExProjectContext.LastSpzPath); if (!ttoT10.Ok) { ApplyHostFail(job, false, ttoT10.Error, "t10_load"); return; } frozen = ttoT10.Decoder; }
				else if (job.DecoderLayout == NeuMatExDecoderLayout.A4Extract)
					{ ApplyHostFail(job, false, "a4_load: no A.4 TTO frozen-decoder sidecar is wired (fail closed; no seed stand-in)", "a4_load"); return; }
				if (!NeuMatExCheckpointProbe.TryConsultForSpz(NeuMatExProjectContext.LastSpzPath, out string ckptTtoError)) { ApplyHostFail(job, false, ckptTtoError, "checkpoint"); return; } if (!string.IsNullOrWhiteSpace(ttoCachedFingerprint) && !TryResolveCachedLmrmSibling(NeuMatExProjectContext.LastSpzPath, ttoCachedFingerprint, out string cachedErr)) { ApplyHostFail(job, false, cachedErr, "cached_lmrm"); return; } var r = NeuMatExTto.Run(new NeuMatExTtoJob {
					Kind = KindTto,
					Profile = job.Profile,
					TtoArm = (string)p["tto_arm"],
					DecoderLayout = job.DecoderLayout,
					FrozenDecoder = frozen,
					ProbeId = (string)p["probe_id"],
					// cmp-28 / R59: the caller names the extract fingerprint of the cached LMRM G-buffers.
					// cmp-62: with an empty ExtractRegistry there is no cached prior to name, so the fingerprint is omitted.
					CachedLmrmFingerprint = ttoCachedFingerprint ?? string.Empty,
					CachedLmrmPrior = !string.IsNullOrWhiteSpace(ttoCachedFingerprint),
					Mis = string.Equals(job.Profile, "paper", StringComparison.Ordinal)
						? NeuMatExTto.MisPaper
						: NeuMatExTto.MisMvpAdaptation,
					SkipOccupancyAcquire = true
				});
				// cmp-68: a stub-ok TTO is never success while CRF is unwired. Named stage, fail closed.
				if (r.Ok && !NeuMatExTto.CrfWired) { ApplyHostFail(job, false, "crf_unwired: TTO CRF step is not wired; the EditMode stub is not success (fail closed)", "crf_unwired"); return; }
				if (r.Ok) {
					// cmp-37: bind-lock manifest to the sibling NeuMatEx/ when a project .spz exists. Success stays false.
					if (!TryPersistBindManifest(job, p, r.ManifestJson, "tto_" + (job.Profile ?? "mvp"), out string ttoPersistErr)) {
						ApplyHostFail(job, false, ttoPersistErr, "persist");
						return;
					}
					job.Stage = r.Stage;
					job.Done = true;
					job.Success = false;
					job.Error = "TTO NVDiffRecMC OPEN; stub is not paper 1000-step (R6/R98)";
				} else {
					ApplyHostFail(job, false, r.Error, r.Stage);
				}
				return;
			}
			if (string.Equals(job.Kind, KindGenerate, StringComparison.Ordinal)) {
				if (!NeuMatExCheckpointProbe.TryConsultForGenerate(NeuMatExProjectContext.LastSpzPath, out string ckptGenError)) { ApplyHostFail(job, false, ckptGenError, "checkpoint"); return; } NeuMatExT10LoadResult t10Load = NeuMatExT10Table5Loader.TryLoadBeside(NeuMatExProjectContext.LastSpzPath); if (!t10Load.Ok) { ApplyHostFail(job, false, t10Load.Error, "t10_load"); return; } if (!string.Equals(job.DecoderLayout, NeuMatExDecoderLayout.Table5TrmBasis, StringComparison.Ordinal)) { ApplyHostFail(job, false, "generate T10 must be table5_trm_basis; A.4 refused (R213)", "t10_load"); return; } var r = NeuMatExGenerate.BindT10(new NeuMatExGenerateJob {
					Kind = KindGenerate,
					Profile = job.Profile,
					T10 = t10Load.Decoder
				});
				if (!r.Ok) {
					ApplyHostFail(job, false, r.Error, r.Stage);
					return;
				}
				// cmp-38: generate success is bind-only here (no Cosmos inference run). Never Success.
				if (!TryPersistBindManifest(job, p, BindLockManifest(job, r.Stage).ToString(), "generate_" + (job.Profile ?? "path_c"), out string genPersistErr)) {
					ApplyHostFail(job, false, genPersistErr, "persist");
					return;
				}
				job.Stage = r.Stage;
				job.Done = true;
				job.Success = false;
				job.Error = "generate bind only; no Cosmos inference run (not success)";
				return;
			}
			if (string.Equals(job.Kind, KindPathCThreeNetTrain, StringComparison.Ordinal)) {
				if (!NeuMatExCheckpointProbe.TryConsultForSpz(NeuMatExProjectContext.LastSpzPath, out string ckptPathCError)) { ApplyHostFail(job, false, ckptPathCError, "checkpoint"); return; } var r = NeuMatExPathCThreeNetTrain.LockGate(new NeuMatExPathCThreeNetJob {
					Kind = KindPathCThreeNetTrain,
					Profile = job.Profile,
					DecoderLayout = job.DecoderLayout
				});
				if (!r.Ok)
					ApplyHostFail(job, false, r.Error, r.Stage);
				else if (!TryPersistBindManifest(job, p, BindLockManifest(job, r.Stage).ToString(), "path_c_train_" + (job.Profile ?? "path_c"), out string pathCPersistErr)) {
					ApplyHostFail(job, false, pathCPersistErr, "persist");
				}
				else {
					ApplyBindOrInference(job, false, r.Stage, null);
				}
			}
		} catch (Exception e) {
			ApplyHostFail(job, false, e.Message, "error");
		}
	}

	// cmp-36: bind/lock manifest goes to the sibling NeuMatEx/ when a project .spz exists; no .spz = session_only.
	// Writes only the manifest JSON, never G-buffers. Inference flags are read here, never set.
	static bool TryPersistBindManifest(NeuMatExRpcJob job, JObject p, string manifestJson, string stem, out string error) {
		NeuMatExSessionPersistJob pj = NeuMatExProjectContext.ApplyTo(
			NeuMatExSessionPersist.FromRpcParams(p), NeuMatExProjectContext.LastSpzPath);
		if (!pj.ProjectOpen) {
			error = null;
			return true;
		}
		NeuMatExSessionPersistResult w = NeuMatExSessionPersist.WriteManifest(
			pj, stem + "_bind.json", manifestJson ?? "{}");
		error = w.Ok ? null : w.Error;
		return w.Ok;
	}

	// cmp-38: host-built bind-lock manifest. States what did not run; never claims success or inference.
	static JObject BindLockManifest(NeuMatExRpcJob job, string stage) {
		return new JObject {
			["kind"] = job.Kind,
			["profile"] = job.Profile,
			["stage"] = stage ?? string.Empty,
			["success"] = false,
			["inference_complete"] = false,
			["train_complete"] = false,
			["claims_paper"] = false,
			["gbuffers_written"] = false
		};
	}

	// cmp-36: bind/lock results are never Success. Only a real inference flag may take the success path.
	static void ApplyBindOrInference(NeuMatExRpcJob job, bool inferenceRan, string stage, string bindError) {
		if (inferenceRan) {
			ApplyHostResult(job, true, null, stage);
			return;
		}
		job.Stage = string.IsNullOrEmpty(stage) ? "bind" : stage;
		job.Done = true;
		job.Success = false;
		job.Error = "bind/lock only; inference not run (not success; no G-buffers)";
	}

	// cmp-27: only the device-wide NVML probe feeds the job. The Unity profiler is per-process and is never wired here.
	// PeakMeasured follows the probe: it becomes true only when a real NVML read returns.
	static void SampleVram(NeuMatExRpcJob job) {
		NeuMatExVramSampleResult s = NeuMatExVramSample.Sample(new INeuMatExVramProbe[] { new NeuMatExVramProbeNvml() });
		if (!s.PeakMeasured || !s.PeakBytes.HasValue) return;
		job.VramSampleCount += s.SampleCount;
		job.VramPeakBytes = job.VramPeakBytes.HasValue
			? Math.Max(job.VramPeakBytes.Value, s.PeakBytes.Value)
			: s.PeakBytes.Value;
		job.VramSource = s.Source;
		job.PeakMeasured = true;
		job.PeakStatus = "measured";
	}

	// cmp-23 / R60: run the sequential-load gate for extract and TTO. Concurrent LMRM+TTO residency is refused
	// at job start by the exclusive slot, so this claim never keeps two residents. Peak is never measured here.
	static bool TryClaimSequentialLoad(NeuMatExRpcJob job, out string error) {
		NeuMatExSequentialLoadResult seq = NeuMatExSequentialLoad.Run(new NeuMatExSequentialLoadJob {
			Artist16GbDevice = true,
			ClaimPaperSuccessOnArtist16Gb = false,
			ConcurrentResidents = false,
			PaperRecipe = string.Empty
		});
		job.SequentialStages = seq.StagesPolicyChecked ?? Array.Empty<string>();
		job.PeakMeasured = seq.PeakMeasured;
		job.PeakStatus = seq.PeakStatus;
		error = seq.Ok ? null : seq.Error;
		return seq.Ok;
	}

	// cmp-22: a successful host run finishes the job and releases the exclusive slot (ExclusiveSlotBusy = !Done).
	// Failure keeps the fail-closed path below unchanged.
	static void ApplyHostResult(NeuMatExRpcJob job, bool ok, string error, string stage) {
		if (!ok) {
			ApplyHostFail(job, false, error, stage);
			return;
		}
		// t9 guard: a host ok result is never success on its own. Success needs a confirmed InferComplete,
		// and no producer sets one yet, so this stays bind-only (not success) until that exists.
		job.Done = true;
		job.Success = false;
		job.Stage = string.IsNullOrEmpty(stage) ? "done" : stage;
		job.Error = "host ok but InferComplete not confirmed; not success";
	}

	static void ApplyHostFail(NeuMatExRpcJob job, bool ok, string error, string stage) {
		if (ok) return;
		job.Done = true;
		job.Success = false;
		job.Stage = string.IsNullOrEmpty(stage) ? "error" : stage;
		job.Error = error ?? "host fail-closed";
	}

	JObject HandleProgress(JToken id, JObject p) {
		string jobId = (string)p["job_id"];
		if (string.IsNullOrEmpty(jobId) || !jobs.TryGetValue(jobId, out NeuMatExRpcJob job))
			return Domain(id, false, "unknown job_id (R202)");
		var result = new JObject {
			["success"] = job.Success,
			["job_id"] = job.JobId,
			["fraction"] = job.Fraction,
			["stage"] = job.Stage,
			["done"] = job.Done
		};
		if (job.Done && !job.Success)
			result["error"] = job.Error;
		if (job.ObsPaths.Count > 0) {
			var obs = new JArray();
			for (int i = 0; i < job.ObsPaths.Count; i++) {
				obs.Add(new JObject {
					["view_index"] = i,
					["channel"] = "rgb",
					["path"] = job.ObsPaths[i]
				});
			}
			result["observations"] = obs;
		}
		if (!string.IsNullOrEmpty(job.ObsError))
			result["observations_error"] = job.ObsError;
		if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal) && !string.IsNullOrEmpty(job.ViewPolicy)) {
			result["manifest"] = new JObject {
				["profile"] = job.Profile,
				["view_policy"] = job.ViewPolicy,
				["live_rt_resample_512"] = job.ResampleLabel,
				["contact_sheet_tiles"] = job.ContactSheetTiles,
				// six_live is never logged as the paper 17+6 set (R17/R206).
				["logged_as_paper"] = false
			};
		}
		if (job.SequentialStages.Length > 0) {
			SampleVram(job);
			var stages = new JArray();
			foreach (string s in job.SequentialStages) stages.Add(s);
			result["sequential"] = new JObject {
				// t9 loop 37 / both: named as a policy check. No stage is executed (stages_executed false).
				["policy_stages"] = stages,
				["stages_executed"] = false,
				["peak_measured"] = job.PeakMeasured,
				["peak_status"] = job.PeakStatus,
				["vram_sample_count"] = job.VramSampleCount,
				["vram_peak_bytes"] = job.VramPeakBytes.HasValue ? (JToken)job.VramPeakBytes.Value : JValue.CreateNull(),
				["vram_source"] = job.VramSource
			};
		}
		AppendFrozenMesh(result, job);
		return Ok(id, result);
	}

	/// <summary>R53: a contact sheet is split into views before LMRM encode. Unsplit or unsplittable sheets fail closed.</summary>
	static bool TryContactSheetSplit(NeuMatExRpcJob job, JObject p, int viewCount, out string error) {
		error = string.Empty;
		job.ContactSheetTiles = 0;
		if (p["contact_sheet_unsplit"] != null && p["contact_sheet_unsplit"].Type == JTokenType.Boolean &&
		    (bool)p["contact_sheet_unsplit"]) {
			error = "contact sheet MUST be split into views before LMRM encode (R53)";
			return false;
		}
		JToken cs = p["contact_sheet"];
		if (cs == null || cs.Type != JTokenType.Object)
			return true;
		JToken w = cs["width"], h = cs["height"], cols = cs["cols"], rows = cs["rows"];
		if (w == null || h == null || cols == null || rows == null) {
			error = "contact_sheet requires width, height, cols, rows (R53)";
			return false;
		}
		NeuMatExContactSheetSplitResult split = NeuMatExContactSheetSplit.Split(
			(int)w, (int)h, (int)cols, (int)rows, viewCount);
		if (!split.Ok) {
			error = split.Error;
			return false;
		}
		job.ContactSheetTiles = split.Tiles.Count;
		return true;
	}

	/// <summary>Label for the live RT size vs the paper 512² input (R206). Unreported size is labelled unknown, never assumed 512.</summary>
	static string ResolveResampleLabel(JObject p) {
		if (p["live_rt_width"] == null || p["live_rt_height"] == null ||
		    p["live_rt_width"].Type == JTokenType.Null || p["live_rt_height"].Type == JTokenType.Null)
			return "unknown:live_rt_size_not_reported";
		int w = (int)p["live_rt_width"];
		int h = (int)p["live_rt_height"];
		if (w == 512 && h == 512) return "none";
		return NeuMatExViewRtCapture.AdaptationResample512;
	}

	/// <summary>Emit one project file path per live view (R206). Missing project folder leaves obs empty and reports why; no inline pixels.</summary>
	// cmp-63: worker delivery runs only after the live observation dump: list the dumped views first, then accept.
	static bool TryWorkerDeliveryAfterDump(NeuMatExRpcJob job, JObject p, int viewCount, out string error, out string stage) {
		error = null;
		stage = null;
		if (!TryWriteWorkerViews(job, p, viewCount, out string viewsErr)) {
			error = viewsErr;
			stage = "worker_views";
			return false;
		}
		if (!NeuMatExWorkerExtract.TryAcceptForProject(NeuMatExProjectContext.LastSpzPath, (string)p["worker_extract_json"], out string acceptErr)) {
			error = acceptErr;
			stage = "worker_extract";
			return false;
		}
		return true;
	}

	// cmp-63: sibling NeuMatEx/worker_views_<profile>.json names exactly the observation files the dump wrote (cap 6, no pad).
	// Flags are written false: a delivered view list is not inference and not success.
	static bool TryWriteWorkerViews(NeuMatExRpcJob job, JObject p, int viewCount, out string error) {
		error = null;
		if (viewCount <= 0 || viewCount > NeuMatExObsWriter.Cap) {
			error = "worker_views: view count must be 1 to " + NeuMatExObsWriter.Cap + " (no pad)";
			return false;
		}
		var views = new JArray();
		for (int i = 0; i < viewCount; i++) {
			string name = NeuMatExObsPaths.ObsFileName(job.JobId, i, "rgb");
			if (name == null) {
				error = "worker_views: unsafe observation name (fail closed)";
				return false;
			}
			views.Add(name);
		}
		var doc = new JObject {
			["job_id"] = job.JobId,
			["profile"] = job.Profile,
			["view_count"] = viewCount,
			["views"] = views,
			["success"] = false,
			["inference_complete"] = false
		};
		NeuMatExSessionPersistJob pj = NeuMatExProjectContext.ApplyTo(
			NeuMatExSessionPersist.FromRpcParams(p), NeuMatExProjectContext.LastSpzPath);
		if (!pj.ProjectOpen) {
			error = "worker_views: no project .spz; not written (fail closed)";
			return false;
		}
		NeuMatExSessionPersistResult w = NeuMatExSessionPersist.WriteManifest(
			pj, "worker_views_" + (job.Profile ?? "mvp") + ".json", doc.ToString());
		error = w.Ok ? null : w.Error;
		return w.Ok;
	}

	// cmp-66 (R59): a named cached LMRM fingerprint must resolve to a real G-buffer file in the sibling NeuMatEx/ folder.
	// Registration alone is not enough. Nothing is invented: an unresolved fingerprint fails closed at cached_lmrm.
	static bool TryResolveCachedLmrmSibling(string spzPath, string fingerprint, out string error) {
		error = null;
		string folder = NeuMatExSessionPersist.ProjectFolderFor(spzPath ?? string.Empty);
		if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) {
			error = "cached_lmrm: no sibling NeuMatEx folder; fingerprint does not resolve (fail closed)";
			return false;
		}
		foreach (string file in Directory.GetFiles(folder)) {
			byte[] bytes;
			try {
				bytes = File.ReadAllBytes(file);
			} catch (IOException) {
				continue;
			}
			if (bytes.Length == 0) continue;
			if (string.Equals(NeuMatExExtractRegistry.Fingerprint(bytes), fingerprint, StringComparison.Ordinal))
				return true;
		}
		error = "cached_lmrm: registered fingerprint does not resolve to a sibling G-buffer file (fail closed)";
		return false;
	}

	static void TryEmitObsPaths(NeuMatExRpcJob job, JObject p, int viewCount) {
		job.ObsPaths.Clear();
		job.ObsError = string.Empty;
		string folder = (string)p["project_neumatex_folder"];
		if (string.IsNullOrEmpty(folder)) {
			job.ObsError = "project_neumatex_folder missing; observations not written (R206)";
			return;
		}
		for (int i = 0; i < viewCount; i++) {
			string path = NeuMatExObsPaths.ObsFilePath(folder, job.JobId, i, "rgb");
			if (path == null) {
				job.ObsPaths.Clear();
				job.ObsError = "unsafe observation path rejected (R206)";
				return;
			}
			job.ObsPaths.Add(path);
		}
	}

	JObject HandleCancel(JToken id, JObject p) {
		string jobId = (string)p["job_id"];
		if (string.IsNullOrEmpty(jobId) || !jobs.TryGetValue(jobId, out NeuMatExRpcJob job))
			return Domain(id, false, "unknown job_id (R202)");
		if (job.Done) {
			var already = new JObject { ["success"] = true, ["cancelled"] = false, ["job_id"] = job.JobId };
			AppendFrozenMesh(already, job);
			return Ok(id, already);
		}
		job.Cancelled = true;
		job.Done = true;
		job.Success = false;
		job.Stage = "error";
		job.Error = "cancelled";
		if (job.Exclusive && string.Equals(exclusiveJobId, job.JobId, StringComparison.Ordinal))
			exclusiveJobId = null;
		var cancelled = new JObject { ["success"] = true, ["cancelled"] = true, ["job_id"] = job.JobId };
		AppendFrozenMesh(cancelled, job);
		return Ok(id, cancelled);
	}

	/// <summary>
	/// Click-select after job_start MUST NOT retarget MeshUid (R206). Host lookup is
	/// sampled once in TryReadMeshId; later selection changes are ignored.
	/// </summary>
	public ushort? FrozenMeshUid(string jobId) {
		NeuMatExRpcJob job = GetJob(jobId);
		return job == null ? null : job.MeshUid;
	}

	static void AppendFrozenMesh(JObject result, NeuMatExRpcJob job) {
		if (job != null && job.MeshUid.HasValue)
			result["mesh_uid"] = job.MeshUid.Value;
	}

	bool ExclusiveSlotBusy() {
		if (string.IsNullOrEmpty(exclusiveJobId))
			return false;
		if (!jobs.TryGetValue(exclusiveJobId, out NeuMatExRpcJob job))
			return false;
		return !job.Done;
	}

	static bool IsScaffoldKind(string kind) =>
		string.Equals(kind, KindCompile, StringComparison.Ordinal) ||
		string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal) ||
		string.Equals(kind, KindPathCThreeNetTrain, StringComparison.Ordinal) ||
		string.Equals(kind, KindGenerate, StringComparison.Ordinal) ||
		string.Equals(kind, KindExtract, StringComparison.Ordinal) ||
		string.Equals(kind, KindTto, StringComparison.Ordinal);

	static bool IsPathCKind(string kind) =>
		string.Equals(kind, KindPathCThreeNetTrain, StringComparison.Ordinal) ||
		string.Equals(kind, KindGenerate, StringComparison.Ordinal);

	static string StageForKind(string kind) {
		if (string.Equals(kind, KindCompile, StringComparison.Ordinal)) return "compile";
		if (string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal)) return "own_basis_train";
		if (string.Equals(kind, KindPathCThreeNetTrain, StringComparison.Ordinal)) return "path_c_three_net_train";
		if (string.Equals(kind, KindGenerate, StringComparison.Ordinal)) return "generate";
		if (string.Equals(kind, KindExtract, StringComparison.Ordinal)) return "extract";
		if (string.Equals(kind, KindTto, StringComparison.Ordinal)) return "tto";
		return "error";
	}

	static bool TryAcceptLayouts(string kind, JObject p, out string layout, out string hashScope, out string error) {
		layout = (string)p["decoder_layout"];
		hashScope = (string)p["hash_scope"];
		error = null;

		if (p["decoder_id_a4"] != null && p["decoder_id_a4"].Type != JTokenType.Null &&
		    p["decoder_id_table5"] != null && p["decoder_id_table5"].Type != JTokenType.Null) {
			error = "MUST NOT mix A.4 and Table 5 decoder_ids on one job (R202/R214)";
			return false;
		}
		JToken idsTok = p["decoder_ids"];
		if (idsTok is JArray ids && ids.Count > 1) {
			error = "MUST NOT mix A.4 and Table 5 decoder_ids on one job (R202/R214)";
			return false;
		}

		if (string.Equals(kind, KindExtract, StringComparison.Ordinal) &&
		    string.IsNullOrWhiteSpace(layout) &&
		    string.Equals((string)p["profile"], "mvp", StringComparison.Ordinal))
			layout = NeuMatExDecoderLayout.MvpLmrm;

		bool needsLayout = string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal) ||
		                   string.Equals(kind, KindPathCThreeNetTrain, StringComparison.Ordinal) ||
		                   string.Equals(kind, KindGenerate, StringComparison.Ordinal) ||
		                   string.Equals(kind, KindExtract, StringComparison.Ordinal) ||
		                   string.Equals(kind, KindTto, StringComparison.Ordinal);
		if (needsLayout && string.IsNullOrWhiteSpace(layout)) {
			error = "decoder_layout is required on train/generate (R202)";
			return false;
		}
		if (string.Equals(kind, KindCompile, StringComparison.Ordinal)) {
			if (string.IsNullOrWhiteSpace(layout))
				layout = NeuMatExDecoderLayout.MvpEvalOnly;
			if (!string.Equals(layout, NeuMatExDecoderLayout.MvpEvalOnly, StringComparison.Ordinal)) {
				error = "kind=compile is mvp_eval_only (R202); MUST NOT attach A.4 or Table 5 layouts";
				return false;
			}
			if (string.IsNullOrWhiteSpace(hashScope))
				hashScope = NeuMatExDecoderGuard.HashScopeEvalOnly;
		}

		if (!string.IsNullOrWhiteSpace(layout)) {
			try {
				string expected = NeuMatExDecoderLayout.HashScopeFor(layout);
				if (string.IsNullOrWhiteSpace(hashScope))
					hashScope = expected;
				NeuMatExDecoderLayout.RequireLayoutMatchesScope(layout, hashScope);
			} catch (ArgumentException e) {
				error = e.Message;
				return false;
			}
		}

		bool a4 = string.Equals(layout, NeuMatExDecoderLayout.A4Extract, StringComparison.Ordinal) ||
		          string.Equals(hashScope, NeuMatExDecoderGuard.HashScopeA4ThreeNet, StringComparison.Ordinal);
		bool table5 = string.Equals(layout, NeuMatExDecoderLayout.Table5TrmBasis, StringComparison.Ordinal) ||
		              string.Equals(hashScope, NeuMatExDecoderGuard.HashScopeTable5ThreeNet, StringComparison.Ordinal);
		if (a4 && table5) {
			error = "MUST NOT mix A.4 and Table 5 decoder_ids on one job (R202/R214)";
			return false;
		}

		if (IsPathCKind(kind) && a4) {
			error = "kind=" + kind + " MUST NOT bind A.4 / a4_extract (Table 5 only) (R213/R214)";
			return false;
		}
		if (string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal) && table5) {
			error = "own_basis_train MUST NOT bind Table 5 / table5_trm_basis (A.4 extract only) (R208/R214)";
			return false;
		}
		if (string.Equals(kind, KindOwnBasisTrain, StringComparison.Ordinal) &&
		    !string.Equals(layout, NeuMatExDecoderLayout.A4Extract, StringComparison.Ordinal)) {
			error = "own_basis_train requires decoder_layout=a4_extract (R208)";
			return false;
		}
		if (IsPathCKind(kind) &&
		    !string.Equals(layout, NeuMatExDecoderLayout.Table5TrmBasis, StringComparison.Ordinal)) {
			error = "kind=" + kind + " requires decoder_layout=table5_trm_basis (R212/R213)";
			return false;
		}
		if (string.Equals(kind, KindExtract, StringComparison.Ordinal) &&
		    string.Equals((string)p["profile"], "mvp", StringComparison.Ordinal) &&
		    string.Equals(layout, NeuMatExDecoderLayout.A4Extract, StringComparison.Ordinal)) {
			error = "kind=extract mvp is T5 mvp_lmrm, not A.4 extract three-net (R208)";
			return false;
		}
		if (string.Equals(kind, KindExtract, StringComparison.Ordinal) && table5) {
			error = "kind=extract MUST NOT bind Table 5 Generate as Wan (R35/R207)";
			return false;
		}

		string decoderId = (string)p["decoder_id"];
		if (!string.IsNullOrEmpty(decoderId)) {
			if (decoderId.IndexOf("latest", StringComparison.OrdinalIgnoreCase) >= 0 ||
			    !decoderId.StartsWith("sha256:", StringComparison.Ordinal)) {
				error = "decoder_id MUST be sha256: + hex (R201); latest / bare hex fail";
				return false;
			}
		}

		if (string.IsNullOrWhiteSpace(layout))
			layout = NeuMatExDecoderLayout.MvpEvalOnly;
		if (string.IsNullOrWhiteSpace(hashScope))
			hashScope = NeuMatExDecoderGuard.HashScopeEvalOnly;
		return true;
	}

	bool TryReadMeshId(JObject p, out ushort? meshUid, out string error) {
		meshUid = null;
		error = null;
		if (p == null || !p.TryGetValue("mesh_id", out JToken tok) || tok == null || tok.Type == JTokenType.Null)
			return true;

		if (tok.Type == JTokenType.String) {
			string s = tok.Value<string>();
			if (string.Equals(s, CurrentSelection, StringComparison.Ordinal)) {
				if (meshLookup == null)
					return FailMesh(out meshUid, out error, "no mesh selected (current_selection) (R206)");
				if (!meshLookup.TryResolveCurrentSelection(out ushort uid, out string resolveErr))
					return FailMesh(out meshUid, out error, resolveErr ?? "no mesh selected (R206)");
				if (uid == 0)
					return FailMesh(out meshUid, out error, "mesh_id=0 is invalid (R206)");
				meshUid = uid;
				return true;
			}
			error = "mesh_id is ushort unique_id, not a filename (R206)";
			return false;
		}

		if (tok.Type == JTokenType.Integer || tok.Type == JTokenType.Float) {
			long n;
			try {
				n = tok.Type == JTokenType.Integer ? tok.Value<long>() : Convert.ToInt64(tok.Value<double>());
			} catch {
				error = "mesh_id is ushort unique_id, not a filename (R206)";
				return false;
			}
			if (n == 0)
				return FailMesh(out meshUid, out error, "mesh_id=0 is invalid (R206)");
			if (n < 1 || n > 65535)
				return FailMesh(out meshUid, out error, "mesh_id MUST be ushort 1–65535 (R206)");
			meshUid = (ushort)n;
			return true;
		}

		error = "mesh_id is ushort unique_id, not a filename (R206)";
		return false;
	}

	static bool FailMesh(out ushort? meshUid, out string error, string message) {
		meshUid = null;
		error = message;
		return false;
	}

	static JObject Ok(JToken id, JObject result) {
		return new JObject {
			["jsonrpc"] = "2.0",
			["id"] = id,
			["result"] = result
		};
	}

	static JObject Domain(JToken id, bool success, string error) {
		return Ok(id, new JObject {
			["success"] = success,
			["error"] = error
		});
	}

	static JObject ProtocolError(JToken id, int code, string message) {
		return new JObject {
			["jsonrpc"] = "2.0",
			["id"] = id ?? JValue.CreateNull(),
			["error"] = new JObject {
				["code"] = code,
				["message"] = message
			}
		};
	}
}

}
