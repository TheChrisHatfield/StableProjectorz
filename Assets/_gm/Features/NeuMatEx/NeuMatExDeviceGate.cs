using System;

// NeuMatEx_REV T9 / R8 shared VRAM-device gate.
//
// Policy cap is USER_CONFIRMED 16 GB device-wide (Unity + one AI resident). Paper recipes
// (Table 5 train, Cosmos 64xA100 / 20K) MUST NOT claim 16 GB success. Peak GB is T9-measured
// and UNRESOLVED until a real device sample exists — this helper MUST NOT invent numbers.
// Cartridge 14 GB pie is ENGINEERING_PROPOSAL, not a lock (R60/R102/R105).

namespace spz.NeuMatEx {

public static class NeuMatExDeviceGate {
	public const string Artist16GbLabel = "artist_16gb";
	public const string RecipeTable5Paper = "paper_table5";
	public const string RecipeCosmos64xA100 = "cosmos_64xa100";
	public const string PeakStatusUnmeasured = "unmeasured";
	public const int PolicyCapGb = 16;

	public const string ErrorTable5On16Gb =
		"MUST NOT run paper-profile Table 5 on the artist 16 GB GPU as a success test (R8/R212).";
	public const string ErrorCosmos64xA100On16Gb =
		"MUST NOT treat Cosmos 64xA100 / 20K as a 16 GB success test (R8/R35).";
	public const string ErrorPaperClaimOn16Gb =
		"MUST NOT claim paper success on the artist 16 GB GPU (R8).";
	public const string ErrorWeightSizeAsPeak =
		"MUST NOT advertise 16 GB success from weight size alone (R8/R105). Peak is unmeasured (T9).";
	public const string ErrorInventedPeak =
		"MUST NOT invent VRAM numbers (R8/T9). Peak remains unmeasured until a device-wide sample exists.";
	public const string ErrorCartridge14GbPie =
		"MUST NOT treat the cartridge 14 GB pie as a lock or as measured peak (R60/R102).";

	public static bool IsArtist16Gb(bool artist16GbDevice, string device) {
		if (artist16GbDevice) return true;
		return string.Equals(device, Artist16GbLabel, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Artist16GbDevice + ClaimPaperSuccess MUST fail. Recipe selects Table 5 vs Cosmos 64xA100 copy.
	/// Returns true when the caller MUST fail closed.
	/// </summary>
	public static bool TryRefusePaperClaimOnArtist16Gb(
		bool artist16GbDevice,
		bool claimPaperSuccess,
		string device,
		string recipe,
		out string error) {
		error = null;
		if (!claimPaperSuccess) return false;
		if (!IsArtist16Gb(artist16GbDevice, device)) return false;
		if (string.Equals(recipe, RecipeCosmos64xA100, StringComparison.Ordinal))
			error = ErrorCosmos64xA100On16Gb;
		else if (string.Equals(recipe, RecipeTable5Paper, StringComparison.Ordinal))
			error = ErrorTable5On16Gb;
		else
			error = ErrorPaperClaimOn16Gb;
		return true;
	}

	public static bool TryRefuseInventedPeak(bool hasInventedPeakGb, out string error) {
		error = null;
		if (!hasInventedPeakGb) return false;
		error = ErrorInventedPeak;
		return true;
	}

	public static bool TryRefuseWeightSizeAs16GbProof(bool claimFromWeightSize, out string error) {
		error = null;
		if (!claimFromWeightSize) return false;
		error = ErrorWeightSizeAsPeak;
		return true;
	}

	public static bool TryRefuseCartridge14GbPie(bool claimPie, out string error) {
		error = null;
		if (!claimPie) return false;
		error = ErrorCartridge14GbPie;
		return true;
	}
}
}
