using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T8 / T5: fail-closed probe for a local Wan/DiT checkpoint folder.
//
// The probe trusts only a manifest the user wrote into the folder. It never guesses filenames, never fetches or
// names remote model slugs, and never loads weights. A verified result means the listed files exist and their
// SHA-256 matches. It does not mean the 17+6 encode ran, and it does not set InferComplete.

namespace spz.NeuMatEx {

public sealed class NeuMatExCheckpointProbeResult {
	public bool Ok;
	public string Error = string.Empty;
	public int FilesVerified;
	// cmp-49: the slots and families the verified manifest declared (empty when not Ok).
	public HashSet<string> Slots = new HashSet<string>(StringComparer.Ordinal);
	public HashSet<string> Families = new HashSet<string>(StringComparer.Ordinal);
}

public static class NeuMatExCheckpointProbe {
	public const string Schema = "neumatex.checkpoint_manifest.v1";
	public const string ManifestFileName = "checkpoint_manifest.json";
	public const string NoEncodeNote = "files verified; no encode run; InferComplete false";
	public const int MaxEntries = 256;

	// cmp-46: every entry names its slot and model family. Mismatches are refused (no cross-family substitution).
	public const string SlotWanDit = "wan_dit";
	public const string SlotWanVae = "wan_vae";
	public const string SlotLmrm = "lmrm";
	public const string SlotGenerate = "generate";
	public const string FamilyWan = "wan";
	public const string FamilyCosmos = "cosmos";
	public const string FamilyLmrm = "lmrm";
	// cmp-53: the T10 Table 5 three-net checkpoint. Its weight loader is not wired, so generate refuses it.
	public const string SlotT10Table5 = "t10_table5";
	public const string FamilyTable5 = "table5";

	public static NeuMatExCheckpointProbeResult Probe(string folder) {
		// t9 loop 15: any parse or IO exception becomes a refusal, so the probe never throws past its Result.
		try {
			return ProbeCore(folder);
		} catch (Exception e) {
			return Fail("probe failed (" + e.GetType().Name + "); fail closed");
		}
	}

	static NeuMatExCheckpointProbeResult ProbeCore(string folder) {
		if (string.IsNullOrEmpty(folder)) return Fail("no checkpoint folder given (fail closed)");
		if (!Directory.Exists(folder)) return Fail("checkpoint folder does not exist (fail closed)");

		string manifestPath = Path.Combine(folder, ManifestFileName);
		if (!File.Exists(manifestPath))
			return Fail(ManifestFileName + " missing; filenames are not guessed (fail closed)");

		JObject doc;
		try {
			doc = JObject.Parse(File.ReadAllText(manifestPath));
		} catch (Exception e) {
			return Fail("manifest unreadable: " + e.Message);
		}
		if ((string)doc["schema"] != Schema) return Fail("schema must be " + Schema);

		JArray entries = doc["entries"] as JArray;
		if (entries == null || entries.Count == 0) return Fail("entries array required and non-empty");
		if (entries.Count > MaxEntries) return Fail("too many entries (cap " + MaxEntries + ")");

		var seen = new HashSet<string>(StringComparer.Ordinal);
		var families = new HashSet<string>(StringComparer.Ordinal);
		var slots = new HashSet<string>(StringComparer.Ordinal);
		int verified = 0;
		for (int i = 0; i < entries.Count; i++) {
			JObject row = entries[i] as JObject;
			if (row == null) return Fail("entry " + i + " is not an object");
			string name = (string)row["name"];
			string fp = (string)row["fingerprint"];

			if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || name == "." || name == "..")
				return Fail("entry " + i + ": name must be a plain filename inside the folder");
			if (!seen.Add(name)) return Fail("entry " + i + ": duplicate name " + name);
			try {
				NeuMatExDecoderGuard.RequireSha256ContentId(fp);
			} catch (ArgumentException e) {
				return Fail("entry " + i + " fingerprint: " + e.Message);
			}

			string slot = (string)row["slot"];
			string family = (string)row["family"];
			string kindError = CheckKind(slot, family);
			if (kindError != null) return Fail("entry " + i + " (" + name + "): " + kindError);
			families.Add(family);
			slots.Add(slot);

			string path = Path.Combine(folder, name);
			if (!File.Exists(path)) return Fail("entry " + i + ": file missing: " + name);
			string actual = Sha256File(path);
			if (!string.Equals(actual, fp, StringComparison.Ordinal))
				return Fail("entry " + i + ": SHA-256 mismatch for " + name);
			verified++;
		}
		if (families.Contains(FamilyLmrm) && families.Count > 1)
			return Fail("LMRM mixed with another model family in one manifest refused (cmp-46)");
		if (families.Contains(FamilyTable5) && families.Count > 1)
			return Fail("table5 mixed with another model family in one manifest refused (cmp-53)");
		return new NeuMatExCheckpointProbeResult { Ok = true, FilesVerified = verified, Slots = slots, Families = families };
	}

	/// <summary>
	/// cmp-47: extract and generate consult the probe when checkpoint_manifest.json sits beside the last .spz.
	/// No manifest or no project means nothing to consult here; the encode still fails closed on its own path.
	/// A refused manifest (mix, kind, hash) fails the job. Never fetches and never sets InferComplete.
	/// </summary>
	public static bool TryConsultForSpz(string spzPath, out string error) {
		error = string.Empty;
		if (string.IsNullOrEmpty(spzPath)) return true;
		string folder = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, ManifestFileName))) return true;
		NeuMatExCheckpointProbeResult r = Probe(folder);
		NeuMatExCheckpointStatus.RecordResult(r);
		if (!r.Ok) {
			error = "checkpoint probe refused: " + r.Error;
			return false;
		}
		return true;
	}

	/// <summary>
	/// cmp-49: own_basis_train consults the probe the same way, but refuses wan and cosmos families and the generate slot.
	/// No manifest beside the last .spz means no consult. Never fetches and never sets InferComplete.
	/// </summary>
	public static bool TryConsultForOwnBasis(string spzPath, out string error) {
		error = string.Empty;
		if (string.IsNullOrEmpty(spzPath)) return true;
		string folder = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, ManifestFileName))) return true;
		NeuMatExCheckpointProbeResult r = Probe(folder);
		NeuMatExCheckpointStatus.RecordResult(r);
		if (!r.Ok) {
			error = "checkpoint probe refused: " + r.Error;
			return false;
		}
		if (r.Families.Contains(FamilyWan) || r.Families.Contains(FamilyCosmos)) {
			error = "checkpoint probe refused: own_basis_train refuses wan and cosmos families (cmp-49)";
			return false;
		}
		if (r.Slots.Contains(SlotGenerate)) {
			error = "checkpoint probe refused: own_basis_train refuses the generate slot (cmp-49)";
			return false;
		}
		return true;
	}

	/// <summary>
	/// cmp-53: generate consults the probe like extract does, then refuses any t10_table5 entry. No table5 weight
	/// loader is wired, so there is no table5 stand-in and no bind. Cosmos stays refused by generate's own Run.
	/// </summary>
	public static bool TryConsultForGenerate(string spzPath, out string error) {
		error = string.Empty;
		if (string.IsNullOrEmpty(spzPath)) return true;
		string folder = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, ManifestFileName))) return true;
		NeuMatExCheckpointProbeResult r = Probe(folder);
		NeuMatExCheckpointStatus.RecordResult(r);
		if (!r.Ok) {
			error = "checkpoint probe refused: " + r.Error;
			return false;
		}
		if (r.Slots.Contains(SlotT10Table5)) {
			// cmp-53: a t10_table5 entry passes only when the explicit sidecar loads and its decoder_id matches.
			NeuMatExT10LoadResult t10 = NeuMatExT10Table5Loader.TryLoadBeside(spzPath);
			if (!t10.Ok) {
				error = "checkpoint probe refused: " + t10.Error;
				return false;
			}
		}
		return true;
	}

	/// <summary>Null when the slot/family pair is allowed; otherwise the refusal reason.</summary>
	public static string CheckKind(string slot, string family) {
		if (slot != SlotWanDit && slot != SlotWanVae && slot != SlotLmrm && slot != SlotGenerate && slot != SlotT10Table5)
			return "slot must be wan_dit, wan_vae, lmrm, generate, or t10_table5";
		if (family != FamilyWan && family != FamilyCosmos && family != FamilyLmrm && family != FamilyTable5)
			return "family must be wan, cosmos, lmrm, or table5";
		if (slot == SlotT10Table5 && family != FamilyTable5) return "t10_table5 slot requires table5 family";
		if (family == FamilyTable5 && slot != SlotT10Table5) return "table5 family only in the t10_table5 slot";
		bool wanSlot = slot == SlotWanDit || slot == SlotWanVae;
		if (wanSlot && family != FamilyWan) return "wan slot requires wan family (Cosmos-as-Wan refused)";
		if (slot == SlotLmrm && family != FamilyLmrm) return "lmrm slot requires lmrm family";
		if (family == FamilyLmrm && slot != SlotLmrm) return "lmrm family only in the lmrm slot";
		if (slot == SlotGenerate && family == FamilyWan) return "generate slot refuses wan family (Wan-as-generate refused)";
		return null;
	}

	public static string Sha256File(string path) {
		using (FileStream fs = File.OpenRead(path))
		using (SHA256 sha = SHA256.Create()) {
			byte[] hash = sha.ComputeHash(fs);
			return "sha256:" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
		}
	}

	static NeuMatExCheckpointProbeResult Fail(string error) =>
		new NeuMatExCheckpointProbeResult { Ok = false, Error = error };
}
}
