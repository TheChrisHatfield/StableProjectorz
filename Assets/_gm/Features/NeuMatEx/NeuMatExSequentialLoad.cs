using System;

// NeuMatEx_REV T9 sequential-load scaffold (R8, R60, R102, R105).
//
// Names R60 stages. Refuses concurrent LMRM+TTO, paper Table 5 / Cosmos 64xA100 as 16 GB
// success, weight-size "proof", and invented peak GB. PeakMeasured stays false — T5/T6
// on-box measurement is still OPEN (SC-007).

namespace spz.NeuMatEx {

public sealed class NeuMatExSequentialLoadJob {
	public bool Artist16GbDevice = true;
	public bool ClaimPaperSuccessOnArtist16Gb;
	public string Device = NeuMatExDeviceGate.Artist16GbLabel;
	/// <summary>paper_table5 | cosmos_64xa100 | empty (policy walk only).</summary>
	public string PaperRecipe = string.Empty;
	public bool ConcurrentResidents;
	public bool ClaimPeakFromWeightSize;
	public bool ClaimCartridge14GbPie;
	/// <summary>If set, Run fails. Scaffold MUST NOT accept a made-up peak.</summary>
	public double? InventedPeakGb;
}

public sealed class NeuMatExSequentialLoadResult {
	public bool Ok;
	public string Error = string.Empty;
	/// <summary>Stages named by the policy check. No stage is loaded or unloaded by this gate (see StagesExecuted).</summary>
	public string[] StagesPolicyChecked = Array.Empty<string>();
	/// <summary>Always false: this scaffold runs no load or unload. A real walk is not implemented.</summary>
	public bool StagesExecuted;
	public bool PeakMeasured;
	public string PeakStatus = NeuMatExDeviceGate.PeakStatusUnmeasured;
	public bool Claims16GbSuccess;
	public int PolicyCapGb = NeuMatExDeviceGate.PolicyCapGb;
}

public static class NeuMatExSequentialLoad {
	public const string StageHostUnity = "host_unity";
	public const string StageLoadLmrmCache = "load_wan_vae_lmrm_cache";
	public const string StageUnloadLmrm = "unload_wan_vae";
	public const string StageLoadTto = "load_tto_tracer";
	public const string StageUnloadTto = "unload_tto_before_viewport";

	public static readonly string[] SequentialStages = {
		StageHostUnity,
		StageLoadLmrmCache,
		StageUnloadLmrm,
		StageLoadTto,
		StageUnloadTto
	};

	public static NeuMatExSequentialLoadResult Run(NeuMatExSequentialLoadJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));

		if (job.ConcurrentResidents)
			return Fail("MUST NOT keep LMRM and TTO resident together (R8/R60). Sequential unload only.");

		if (NeuMatExDeviceGate.TryRefuseCartridge14GbPie(job.ClaimCartridge14GbPie, out string pieErr))
			return Fail(pieErr);
		if (NeuMatExDeviceGate.TryRefuseWeightSizeAs16GbProof(job.ClaimPeakFromWeightSize, out string wtErr))
			return Fail(wtErr);
		if (NeuMatExDeviceGate.TryRefuseInventedPeak(job.InventedPeakGb.HasValue, out string invErr))
			return Fail(invErr);

		if (NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			    job.Artist16GbDevice,
			    job.ClaimPaperSuccessOnArtist16Gb,
			    job.Device,
			    job.PaperRecipe,
			    out string claimErr))
			return Fail(claimErr);

		return new NeuMatExSequentialLoadResult {
			Ok = true,
			StagesPolicyChecked = (string[])SequentialStages.Clone(),
			StagesExecuted = false,
			PeakMeasured = false,
			PeakStatus = NeuMatExDeviceGate.PeakStatusUnmeasured,
			Claims16GbSuccess = false,
			PolicyCapGb = NeuMatExDeviceGate.PolicyCapGb
		};
	}

	public static void RequireMeasuredPeak(NeuMatExSequentialLoadResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.PeakMeasured)
			throw new ArgumentException(
				"T9 peak is unmeasured (R8/R102/R106). Sequential policy is not a 16 GB proof.");
	}

	static NeuMatExSequentialLoadResult Fail(string error) =>
		new NeuMatExSequentialLoadResult {
			Ok = false,
			Error = error,
			PeakMeasured = false,
			PeakStatus = NeuMatExDeviceGate.PeakStatusUnmeasured,
			Claims16GbSuccess = false
		};
}
}
