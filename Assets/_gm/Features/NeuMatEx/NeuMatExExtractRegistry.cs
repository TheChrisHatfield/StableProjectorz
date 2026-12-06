using System;
using System.Collections.Generic;
using System.Security.Cryptography;

// NeuMatEx_REV T5/T6 extract fingerprint registry (R59).
//
// A cached LMRM G-buffer fingerprint is sha256 of the extract's output bytes. TTO accepts a fingerprint only when a
// real extract registered it. Nothing here invents buffers: Register is called only with bytes an extract produced.
// Today no extract produces G-buffers (LMRM and paper Run stop at bind/lock with InferComplete=false), so the
// registry stays empty in the live path. Registry is in-process only.

namespace spz.NeuMatEx {

public static class NeuMatExExtractRegistry {
	static readonly HashSet<string> registered = new HashSet<string>(StringComparer.Ordinal);

	/// <summary>sha256 of the extract output bytes, as "sha256:&lt;64 lowercase hex&gt;".</summary>
	public static string Fingerprint(byte[] outputBytes) {
		if (outputBytes == null || outputBytes.Length == 0)
			throw new ArgumentException("extract output bytes required; MUST NOT fingerprint empty or invented buffers (R59).");
		using (var sha = SHA256.Create()) {
			byte[] hash = sha.ComputeHash(outputBytes);
			return NeuMatExDecoderGuard.Sha256Prefix + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
		}
	}

	/// <summary>Called only by an extract that produced real output bytes.</summary>
	public static void Register(string fingerprint) {
		if (!NeuMatExTto.TryRequireNamedExtractFingerprint(fingerprint, out string err))
			throw new ArgumentException(err);
		registered.Add(fingerprint);
	}

	public static bool IsRegistered(string fingerprint) =>
		!string.IsNullOrEmpty(fingerprint) && registered.Contains(fingerprint);

	public static int Count => registered.Count;

	/// <summary>Sorted copy of registered fingerprints (for persist).</summary>
	public static string[] Snapshot() {
		var a = new string[registered.Count];
		registered.CopyTo(a);
		Array.Sort(a, StringComparer.Ordinal);
		return a;
	}

	public static void ClearAll() => registered.Clear();
}
}
