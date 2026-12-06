using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV R211 held-out relight harness (eval.held_out_relight_harness, SC-006 protocol body).
//
// Distinct from T3 NeuMatExRelightHarness (SC-001 two-light analytical-T1). This class MUST NOT reuse
// that evaluator as neural relight (R68, R205, R211).
//
// Scaffold: fail-closed protocol + mvp two-light D_neu diagnostic labeled adaptation.
// Paper four-HDRI SC-006 does not pass here: worker D_neu images wait on R210; HDRI file names are
// UNRESOLVED (R86) and MUST NOT be invented.

namespace spz.NeuMatEx {

public sealed class NeuMatExHeldOutRelightJob {
	public NeuMatExMaterialPackage Package;
	public NeuMatExThreeNetBackend Decoder;
	public string Profile = "mvp";
	/// <summary>Caller-supplied opaque probe ids. Paper / full harness requires exactly four. No default HDRI names.</summary>
	public string[] ProbeIds;
	/// <summary>TTO training light (R13/R54). Must not equal a held-out probe.</summary>
	public string TtoTrainingProbeId;
	/// <summary>Held-out view ids. MUST NOT be six_live or LMRM 17+6 logged as Tab. 1 relight (R85 vs R86).</summary>
	public string ViewPolicy;
	/// <summary>mvp MAY run two-light D_neu diagnostic. paper MUST NOT use this as SC-006.</summary>
	public bool TwoLightMvpDiagnostic;
	/// <summary>If set to analytical-T1 the job MUST fail (R211 RenderBackend=D_neu).</summary>
	public string RequestedRenderBackend = NeuMatExHeldOutRelightHarness.RenderBackendDNeu;
	/// <summary>Forbidden: T3 analytical composite as neural relight.</summary>
	public bool UseAnalyticalT1Composite;
	public bool WorkerDneuFixturePresent;
	public bool HdriFilesResolved;
	public bool HasGroundTruthNeuralMaps;
}

public sealed class NeuMatExHeldOutRelightReport {
	public bool Ok;
	public string Error = string.Empty;
	public string RenderBackend = string.Empty;
	public string DecoderId = string.Empty;
	public string HashScope = string.Empty;
	public string DecoderLayout = string.Empty;
	public string Profile = string.Empty;
	public readonly List<string> ProbeIds = new List<string>();
	public string SiPsnr = "N/A";
	public string GateLogged = string.Empty;
	public bool LoggedAsSc006;
	public string Fidelity = string.Empty;
	public string ManifestJson = string.Empty;
	public NeuMatExVec3 RadianceLightA;
	public NeuMatExVec3 RadianceLightB;
	public readonly List<string> Failures = new List<string>();
}

public static class NeuMatExHeldOutRelightHarness {
	public const string RenderBackendDNeu = "D_neu";
	public const string RenderBackendAnalyticalT1 = "analytical-T1";
	public const string Kind = "held_out_relight";
	public const int RequiredProbeSlots = 4;
	public const string MvpDiagnosticGate = "adaptation_two_light_d_neu";
	public const string Sc006Gate = "SC-006";

	public static NeuMatExHeldOutRelightReport Run(NeuMatExHeldOutRelightJob job) {
		var report = new NeuMatExHeldOutRelightReport();
		if (job == null) return Fail(report, "held-out relight job is required (R211).");

		report.Profile = job.Profile ?? "";
		report.RenderBackend = RenderBackendDNeu;
		report.Fidelity = "paper-specified Tab. 1 four held-out HDRI protocol; HDRI file names UNRESOLVED (R86/R211)";

		if (job.UseAnalyticalT1Composite)
			return Fail(report, "MUST NOT use T3 analytical composite as neural relight (R211).");
		if (string.Equals(job.RequestedRenderBackend, RenderBackendAnalyticalT1, StringComparison.OrdinalIgnoreCase) ||
		    (job.RequestedRenderBackend ?? "").IndexOf("analytical", StringComparison.OrdinalIgnoreCase) >= 0)
			return Fail(report, "RenderBackend must be D_neu, never analytical-T1 (R211).");

		if (job.Package == null)
			return Fail(report, "compiled neural package is required (R211).");
		if (job.Decoder == null)
			return Fail(report, "worker D_neu three-net decoder is required (R211).");

		string scope = string.IsNullOrWhiteSpace(job.Package.HashScope)
			? NeuMatExDecoderGuard.HashScopeEvalOnly
			: job.Package.HashScope.Trim();
		report.HashScope = scope;
		report.DecoderId = job.Decoder.DecoderId ?? "";
		report.DecoderLayout = job.Decoder.LayoutName ?? job.Package.DecoderLayout ?? "";

		if (scope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			return Fail(report, "eval_only packages MUST fail this harness (R211). Frozen three-net required.");
		if (!NeuMatExDecoderGuard.IsThreeNetScope(scope))
			return Fail(report, "held-out relight requires hash_scope=a4_three_net or table5_three_net (R211).");
		if (job.Decoder.HashScope != scope)
			return Fail(report, "package hash_scope must match the bound three-net (R205/R211).");
		if (string.IsNullOrEmpty(job.Package.DecoderLayout) || job.Package.DecoderLayout != job.Decoder.LayoutName)
			return Fail(report, "decoder_layout must match the three-net bind (R202/R205/R211).");
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(job.Package.DecoderId);
			NeuMatExDecoderGuard.RequireSameId(job.Decoder.DecoderId, job.Package.DecoderId, "R211 package vs D_neu");
		} catch (Exception e) {
			return Fail(report, e.Message);
		}

		string profile = (job.Profile ?? "").Trim();
		if (profile != "mvp" && profile != "paper")
			return Fail(report, "profile must be mvp or paper (R46/R211). path_c generate is not SC-006.");

		if (LooksLikeTab1InputViews(job.ViewPolicy))
			return Fail(report, "MUST NOT log six_live or LMRM 17+6 as Tab. 1 relight (R85 vs R86/R211).");

		if (job.TwoLightMvpDiagnostic) {
			if (profile != "mvp")
				return Fail(report, "two-light D_neu diagnostic is mvp adaptation only; paper MUST run four-HDRI R211 (R68).");
			// Loop 12 fix: the diagnostic reports Ok and echoes probe ids, so it applies the same id rules as SC-006.
			if (!TryValidateDiagnosticProbeIds(job, out string diagIdError))
				return Fail(report, diagIdError);
			report.GateLogged = MvpDiagnosticGate;
			report.LoggedAsSc006 = false;
			report.Fidelity = "adaptation: mvp two-light D_neu diagnostic; MUST NOT log as SC-006 / Tab. 1 (R211)";
			ApplyTwoLightDneu(job, report);
			report.ManifestJson = Manifest(job, report);
			report.Ok = report.Failures.Count == 0;
			if (!report.Ok) report.Error = string.Join("; ", report.Failures);
			return report;
		}

		if (!TryBindFourProbeSlots(job, report, out string probeError))
			return Fail(report, probeError);

		if (!string.IsNullOrWhiteSpace(job.TtoTrainingProbeId)) {
			for (int i = 0; i < report.ProbeIds.Count; i++) {
				if (string.Equals(report.ProbeIds[i], job.TtoTrainingProbeId.Trim(), StringComparison.Ordinal))
					return Fail(report, "held-out probe_id MUST NOT be the TTO training light (R13/R54/R211).");
			}
		}

		report.SiPsnr = job.HasGroundTruthNeuralMaps ? "pending_worker" : "N/A";
		report.LoggedAsSc006 = false;
		report.GateLogged = profile == "paper" ? "SC-006_protocol_incomplete" : "mvp_held_out_not_sc006";
		report.ManifestJson = Manifest(job, report);

		if (!job.HdriFilesResolved)
			return Fail(report, "four held-out HDRI file names are UNRESOLVED (R86/R211). MUST NOT invent filenames; persist probe_id slots only.");
		if (!job.WorkerDneuFixturePresent)
			return Fail(report, "worker D_neu render fixture is required until R210; viewport is not R211 evidence.");

		return Fail(report, "paper-profile SC-006 metrics are not produced by this scaffold (R211).");
	}

	/// <summary>Loop 12: optional probe ids on the mvp diagnostic must not be invented filenames, duplicates, or the TTO light.</summary>
	static bool TryValidateDiagnosticProbeIds(NeuMatExHeldOutRelightJob job, out string error) {
		error = null;
		if (job.ProbeIds == null) return true;
		string tto = string.IsNullOrWhiteSpace(job.TtoTrainingProbeId) ? null : job.TtoTrainingProbeId.Trim();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		for (int i = 0; i < job.ProbeIds.Length; i++) {
			if (string.IsNullOrWhiteSpace(job.ProbeIds[i])) continue;
			string id = job.ProbeIds[i].Trim();
			if (LooksInventedHdriFilename(id)) {
				error = "MUST NOT invent HDRI filenames to tick R211 (file names UNRESOLVED). Persist opaque probe_id only.";
				return false;
			}
			if (!seen.Add(id)) {
				error = "diagnostic probe_id slots must be distinct (R86/R211).";
				return false;
			}
			if (tto != null && string.Equals(id, tto, StringComparison.Ordinal)) {
				error = "held-out probe_id MUST NOT be the TTO training light (R13/R54/R211).";
				return false;
			}
		}
		return true;
	}

	static void ApplyTwoLightDneu(NeuMatExHeldOutRelightJob job, NeuMatExHeldOutRelightReport report) {
		NeuMatExVec3 view = new NeuMatExVec3(0.3, 0.0, 1.0).Normalize();
		NeuMatExVec3 mirror = new NeuMatExVec3(-view.X, -view.Y, view.Z).Normalize();
		NeuMatExVec3 off = new NeuMatExVec3(0.9, 0.0, 0.44).Normalize();
		NeuMatExEvalOutput a = job.Decoder.EvalForward(job.Package.SpecularLatent, mirror, view);
		NeuMatExEvalOutput b = job.Decoder.EvalForward(job.Package.SpecularLatent, off, view);
		report.RadianceLightA = a.FNeu;
		report.RadianceLightB = b.FNeu;
		if (job.ProbeIds != null) {
			for (int i = 0; i < job.ProbeIds.Length; i++) {
				if (!string.IsNullOrWhiteSpace(job.ProbeIds[i]))
					report.ProbeIds.Add(job.ProbeIds[i].Trim());
			}
		}
	}

	static bool TryBindFourProbeSlots(NeuMatExHeldOutRelightJob job, NeuMatExHeldOutRelightReport report, out string error) {
		error = null;
		if (job.ProbeIds == null || job.ProbeIds.Length != RequiredProbeSlots) {
			error = "four probe_id slots are required (R86/R211). MUST NOT invent HDRI filenames.";
			return false;
		}
		var seen = new HashSet<string>(StringComparer.Ordinal);
		for (int i = 0; i < job.ProbeIds.Length; i++) {
			string id = job.ProbeIds[i];
			if (string.IsNullOrWhiteSpace(id)) {
				error = "each of four probe_id slots must be a non-empty caller id (R69/R211). No default HDRI names.";
				return false;
			}
			id = id.Trim();
			if (LooksInventedHdriFilename(id)) {
				error = "MUST NOT invent HDRI filenames to tick R211 (file names UNRESOLVED). Persist opaque probe_id only.";
				return false;
			}
			if (!seen.Add(id)) {
				error = "four probe_id slots must be distinct (R86/R211).";
				return false;
			}
			report.ProbeIds.Add(id);
		}
		return true;
	}

	/// <summary>
	/// Rejects scaffold-invented measured-HDRI names. Caller opaque ids (probe_0, held_out_slot_1) are allowed.
	/// Poly Haven / Boiler Room remain generation defaults (R13), not extract MUST, and are not filled in here.
	/// </summary>
	public static bool LooksInventedHdriFilename(string id) {
		if (string.IsNullOrWhiteSpace(id)) return false;
		string s = id.Trim().ToLowerInvariant();
		if (s.EndsWith(".hdr") || s.EndsWith(".exr") || s.EndsWith(".hdri")) return true;
		if (s.Contains("skybox") || s.Contains("color_picker") || s.Contains("polyhaven") || s.Contains("boiler"))
			return true;
		return false;
	}

	static bool LooksLikeTab1InputViews(string viewPolicy) {
		if (string.IsNullOrWhiteSpace(viewPolicy)) return false;
		string v = viewPolicy.Trim();
		return string.Equals(v, "six_live", StringComparison.OrdinalIgnoreCase) ||
		       string.Equals(v, "paper_17_6", StringComparison.OrdinalIgnoreCase) ||
		       string.Equals(v, "lmrm_17_6", StringComparison.OrdinalIgnoreCase);
	}

	static string Manifest(NeuMatExHeldOutRelightJob job, NeuMatExHeldOutRelightReport report) {
		var probes = new JArray();
		for (int i = 0; i < report.ProbeIds.Count; i++) probes.Add(report.ProbeIds[i]);
		return new JObject {
			["kind"] = Kind,
			["profile"] = report.Profile,
			["decoder_id"] = report.DecoderId,
			["hash_scope"] = report.HashScope,
			["decoder_layout"] = report.DecoderLayout,
			["probe_id"] = probes,
			["probe_id_slots"] = RequiredProbeSlots,
			["RenderBackend"] = report.RenderBackend,
			["siPSNR"] = report.SiPsnr,
			["gate"] = report.GateLogged,
			["logged_as_sc006"] = report.LoggedAsSc006,
			["fidelity"] = report.Fidelity,
			["tto_training_probe_id"] = job.TtoTrainingProbeId ?? "",
			["hdri_filenames"] = "UNRESOLVED"
		}.ToString(Newtonsoft.Json.Formatting.None);
	}

	static NeuMatExHeldOutRelightReport Fail(NeuMatExHeldOutRelightReport report, string error) {
		report.Ok = false;
		report.Error = error;
		report.Failures.Add(error);
		if (string.IsNullOrEmpty(report.RenderBackend))
			report.RenderBackend = RenderBackendDNeu;
		if (report.LoggedAsSc006)
			report.LoggedAsSc006 = false;
		return report;
	}
}

}
