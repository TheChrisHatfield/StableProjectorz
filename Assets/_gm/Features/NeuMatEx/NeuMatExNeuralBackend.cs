using System;
using System.Security.Cryptography;

// NeuMatEx_REV T2 - versioned neural backend stub (spec R1, R3, R51, R91).
//
// Fidelity labels (R9 / R65):
//  - Eval decoder is 4 hidden layers x width 64 with exponential activation, outputs f_neu (RGB), T_neu, R_neu:
//    paper-specified widths and activation (spec R3 / R72; TRM sec. 4.1). Weights here are SEEDED RANDOM,
//    untrained. They are NOT a paper decoder (spec R117). The decoder_id hash is therefore a stub identity.
//  - decoder_id = SHA-256 over architecture tag and all weights/biases: paper-specified direction (R51, content hash).
//    Hash scope is eval-decoder only; R72 requires the sampling (2x32) and albedo (3x64) nets in the hash too.
//    adaptation: those two nets are NOT built in this slice (open).
//  - Input layout [latent(6), wi(3), wo(3)] and output layout [f_r,f_g,f_b, T, R]: adaptation. The spec fixes the
//    I/O quantities (f, T, R) but not the direction encoding or packing. Rectified outputs (max 0) and the clamp of
//    pre-activations before exp are numeric adaptations.
//  - Latent buffers hold two RGB maps per texel (l0..2 = map A, l3..5 = map B): paper-specified two-texture layout (R33).
//  - Latent / decoder mixing is refused: R1 (independently trained 6D latents must not mix), R91 (match is by id, not shape).

namespace spz.NeuMatEx {

/// <summary>Thrown when latents or a package are used with a different decoder_id (R1 / R19 / R91). Fail loudly.</summary>
public sealed class NeuMatExDecoderMismatchException : InvalidOperationException {
	public NeuMatExDecoderMismatchException(string message) : base(message) { }
}

/// <summary>Bound decoder identity for load/bake (T2 eval-only or A.4/Table 5 three-net).</summary>
public interface INeuMatExBoundDecoder {
	string DecoderId { get; }
	string HashScope { get; }
}

public static class NeuMatExDecoderGuard {
	public const string LatestAlias = "latest";
	public const string HashScopeEvalOnly = "eval_only";
	public const string HashScopeA4ThreeNet = "a4_three_net";
	public const string HashScopeTable5ThreeNet = "table5_three_net";
	public const string HashScopeMvpLmrm = "mvp_lmrm";
	public const string Sha256Prefix = "sha256:";

	/// <summary>R51: empty or "latest" is never a valid decoder identity.</summary>
	public static void RequireUsableId(string decoderId) {
		if (string.IsNullOrWhiteSpace(decoderId))
			throw new ArgumentException("decoder_id is empty. Load must fail (R51).");
		if (string.Equals(decoderId.Trim(), LatestAlias, StringComparison.OrdinalIgnoreCase))
			throw new ArgumentException("decoder_id 'latest' is not a content hash. Load must fail (R51).");
	}

	/// <summary>T3b/T7 full load: decoder_id MUST be sha256: + 64 lowercase hex (R201).</summary>
	public static void RequireSha256ContentId(string decoderId) {
		RequireUsableId(decoderId);
		string id = decoderId.Trim();
		if (!id.StartsWith(Sha256Prefix, StringComparison.Ordinal))
			throw new ArgumentException("decoder_id is bare hex or missing sha256: prefix. Full load must fail (R201/R205).");
		string hex = id.Substring(Sha256Prefix.Length);
		if (hex.Length != 64)
			throw new ArgumentException("decoder_id sha256 payload must be 64 hex digits (R201).");
		for (int i = 0; i < hex.Length; i++) {
			char c = hex[i];
			bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
			if (!ok) throw new ArgumentException("decoder_id sha256 payload must be lowercase hex (R201).");
		}
	}

	public static bool IsThreeNetScope(string hashScope) =>
		hashScope == HashScopeA4ThreeNet || hashScope == HashScopeTable5ThreeNet;

	public static void RequireUnitDirection(NeuMatExVec3 v, string name) {
		if (!v.IsFinite)
			throw new ArgumentException(name + " must be a finite unit direction (R3/R201).");
		if (Math.Abs(v.Length - 1.0) > 1e-6)
			throw new ArgumentException(name + " must be a unit direction (non-unit ω fails, R3/R201).");
	}

	/// <summary>R1 / R91: any id mismatch is a hard failure, never a silent decode.</summary>
	public static void RequireSameId(string expected, string actual, string context) {
		if (!string.Equals(expected, actual, StringComparison.Ordinal))
			throw new NeuMatExDecoderMismatchException(
				$"{context}: decoder id mismatch (expected '{expected}', got '{actual}'). Refusing to mix or decode across decoder ids (R1/R19/R91).");
	}
}

public struct NeuMatExEvalOutput {
	/// <summary>f_neu, RGB (TRM eq. 2 specular neural term).</summary>
	public NeuMatExVec3 FNeu;
	/// <summary>T_neu(wi) transmission/albedo scalar (TRM eq. 2, sec. 4.1).</summary>
	public double TNeu;
	/// <summary>R_neu(wi) luminance reflectance for lobe MIS (R41).</summary>
	public double RNeu;
}

/// <summary>Versioned evaluation decoder. One instance is one decoder_id.</summary>
public sealed class NeuMatExEvalDecoder : INeuMatExBoundDecoder {
	public const string ArchTag = "trm41-eval-4x64-exp-v0";
	public const int LatentDim = NeuMatExLatentBuffer.Channels;
	public const int DirectionDim = 3;
	public const int InputDim = LatentDim + DirectionDim + DirectionDim;
	public const int OutputDim = 5;
	public const int HiddenWidth = 64;
	public const int HiddenLayers = 4;
	const double PreActivationClamp = 20.0; // adaptation: numeric guard before exp

	readonly int[] inDims;
	readonly int[] outDims;
	readonly double[][] weights;
	readonly double[][] biases;

	public string DecoderId { get; private set; }
	public int Seed { get; }
	public int LayerCount => weights.Length;
	/// <summary>T2 stub hashes eval only (R205). Three-net scopes are later extract/train.</summary>
	public string HashScope => NeuMatExDecoderGuard.HashScopeEvalOnly;

	public NeuMatExEvalDecoder(int seed) {
		Seed = seed;
		int layerCount = HiddenLayers + 1;
		inDims = new int[layerCount];
		outDims = new int[layerCount];
		weights = new double[layerCount][];
		biases = new double[layerCount][];
		for (int l = 0; l < layerCount; l++) {
			inDims[l] = l == 0 ? InputDim : HiddenWidth;
			outDims[l] = l == layerCount - 1 ? OutputDim : HiddenWidth;
		}

		var rng = new SplitMix64((ulong)(uint)seed);
		for (int l = 0; l < layerCount; l++) {
			double scale = 1.0 / Math.Sqrt(inDims[l]);
			weights[l] = new double[inDims[l] * outDims[l]];
			biases[l] = new double[outDims[l]];
			for (int i = 0; i < weights[l].Length; i++) weights[l][i] = rng.NextSymmetric(scale);
			for (int i = 0; i < biases[l].Length; i++) biases[l][i] = rng.NextSymmetric(scale);
		}

		DecoderId = ComputeDecoderId(ArchTag, weights, biases);
	}

	/// <summary>Fingerprint of eval weights only. Path A uses the three-net fingerprint, not this.</summary>
	public string EvalWeightFingerprint() => ComputeDecoderId(ArchTag, weights, biases);

	public int WeightCount(int layer) => weights[layer].Length;

	public int BiasCount(int layer) => biases[layer].Length;

	/// <summary>T10 own-basis train may step eval weights. Rehash via <see cref="Rehash"/> after a stage.</summary>
	public void AddWeight(int layer, int index, double delta) {
		weights[layer][index] += delta;
	}

	public void AddBias(int layer, int index, double delta) {
		biases[layer][index] += delta;
	}

	public void Rehash() {
		DecoderId = ComputeDecoderId(ArchTag, weights, biases);
	}

	public void CopyAllWeights(out double[][] w, out double[][] b) {
		w = CloneLayers(weights);
		b = CloneLayers(biases);
	}

	public void LoadAllWeights(double[][] w, double[][] b) {
		if (w == null || b == null) throw new ArgumentException("eval sidecar layers missing (R205).");
		if (w.Length != weights.Length || b.Length != biases.Length)
			throw new ArgumentException("eval sidecar layer count mismatch (R205).");
		for (int l = 0; l < weights.Length; l++) {
			if (w[l] == null || b[l] == null || w[l].Length != weights[l].Length || b[l].Length != biases[l].Length)
				throw new ArgumentException("eval sidecar layer '" + l + "' is partial or corrupt (R205).");
			RequireFinite(w[l], "eval.w[" + l + "]");
			RequireFinite(b[l], "eval.b[" + l + "]");
			Array.Copy(w[l], weights[l], w[l].Length);
			Array.Copy(b[l], biases[l], b[l].Length);
		}
		Rehash();
	}

	static double[][] CloneLayers(double[][] src) {
		var dst = new double[src.Length][];
		for (int i = 0; i < src.Length; i++) dst[i] = (double[])src[i].Clone();
		return dst;
	}

	internal static void RequireFinite(double[] v, string name) {
		for (int i = 0; i < v.Length; i++) {
			if (double.IsNaN(v[i]) || double.IsInfinity(v[i]))
				throw new ArgumentException(name + " contains non-finite values (R205).");
		}
	}

	/// <summary>Content hash of architecture tag and all eval weights/biases (R51).</summary>
	public static string ComputeDecoderId(string archTag, double[][] w, double[][] b) {
		using (var sha = SHA256.Create()) {
			var tagBytes = System.Text.Encoding.UTF8.GetBytes(archTag);
			int total = tagBytes.Length;
			for (int l = 0; l < w.Length; l++) total += (w[l].Length + b[l].Length) * sizeof(double);
			var buffer = new byte[total];
			Buffer.BlockCopy(tagBytes, 0, buffer, 0, tagBytes.Length);
			int offset = tagBytes.Length;
			for (int l = 0; l < w.Length; l++) {
				Buffer.BlockCopy(w[l], 0, buffer, offset, w[l].Length * sizeof(double));
				offset += w[l].Length * sizeof(double);
				Buffer.BlockCopy(b[l], 0, buffer, offset, b[l].Length * sizeof(double));
				offset += b[l].Length * sizeof(double);
			}
			byte[] hash = sha.ComputeHash(buffer);
			return "sha256:" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
		}
	}

	/// <summary>Forward pass on a raw input vector [latent(6), wi(3), wo(3)]. Length must equal InputDim.</summary>
	public NeuMatExEvalOutput Forward(double[] input) {
		if (input == null) throw new ArgumentNullException(nameof(input));
		if (input.Length != InputDim)
			throw new ArgumentException($"Eval decoder input must have {InputDim} values, got {input.Length}.", nameof(input));
		// Loop 18 fix: a NaN latent propagated through every layer and came back as a NaN radiance with no error.
		for (int i = 0; i < LatentDim; i++) {
			if (!double.IsFinite(input[i])) throw new ArgumentException("Latent values must be finite (R33).", nameof(input));
		}
		var wi = new NeuMatExVec3(input[6], input[7], input[8]);
		var wo = new NeuMatExVec3(input[9], input[10], input[11]);
		NeuMatExDecoderGuard.RequireUnitDirection(wi, "wi");
		NeuMatExDecoderGuard.RequireUnitDirection(wo, "wo");

		double[] h = input;
		for (int l = 0; l < weights.Length; l++) {
			var next = new double[outDims[l]];
			bool hidden = l < weights.Length - 1;
			for (int o = 0; o < outDims[l]; o++) {
				double s = biases[l][o];
				int row = o * inDims[l];
				for (int i = 0; i < inDims[l]; i++) s += weights[l][row + i] * h[i];
				next[o] = hidden ? Math.Exp(Math.Max(-PreActivationClamp, Math.Min(PreActivationClamp, s))) : s;
			}
			h = next;
		}

		return new NeuMatExEvalOutput {
			FNeu = new NeuMatExVec3(Math.Max(0.0, h[0]), Math.Max(0.0, h[1]), Math.Max(0.0, h[2])),
			TNeu = Math.Max(0.0, h[3]),
			RNeu = Math.Max(0.0, h[4])
		};
	}

	/// <summary>Forward pass for one latent (6 values) at a direction pair.</summary>
	public NeuMatExEvalOutput Forward(double[] latent6, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		if (latent6 == null) throw new ArgumentNullException(nameof(latent6));
		if (latent6.Length != LatentDim)
			throw new ArgumentException($"Latent must have {LatentDim} values, got {latent6.Length}.", nameof(latent6));
		var input = new double[InputDim];
		NeuMatExDecoderGuard.RequireUnitDirection(wi, "wi");
		NeuMatExDecoderGuard.RequireUnitDirection(wo, "wo");
		Array.Copy(latent6, 0, input, 0, LatentDim);
		input[6] = wi.X; input[7] = wi.Y; input[8] = wi.Z;
		input[9] = wo.X; input[10] = wo.Y; input[11] = wo.Z;
		return Forward(input);
	}

	/// <summary>Evaluate one texel of a latent buffer. Refuses buffers from another decoder_id (R1).</summary>
	public NeuMatExEvalOutput EvaluateTexel(NeuMatExLatentBuffer buffer, int texel, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		if (buffer == null) throw new ArgumentNullException(nameof(buffer));
		NeuMatExDecoderGuard.RequireSameId(DecoderId, buffer.DecoderId, "EvaluateTexel");
		return Forward(buffer.ReadTexel(texel), wi, wo);
	}

	/// <summary>Small deterministic PRNG so the seeded weights are platform-independent.</summary>
	sealed class SplitMix64 {
		ulong state;
		public SplitMix64(ulong seed) { state = seed; }

		public double NextSymmetric(double amplitude) {
			state += 0x9E3779B97F4A7C15UL;
			ulong z = state;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			z = z ^ (z >> 31);
			double unit = (z >> 11) * (1.0 / 9007199254740992.0); // [0,1)
			return (unit * 2.0 - 1.0) * amplitude;
		}
	}
}

/// <summary>Latent texels bound to one decoder_id. Mixing across ids is refused.</summary>
public sealed class NeuMatExLatentBuffer {
	public const int Channels = 6; // two RGB maps: map A = l0..2, map B = l3..5 (R33)

	public string DecoderId { get; }
	readonly double[] data;

	public int TexelCount => data.Length / Channels;

	public NeuMatExLatentBuffer(string decoderId, double[] values) {
		NeuMatExDecoderGuard.RequireUsableId(decoderId);
		if (values == null || values.Length == 0 || values.Length % Channels != 0)
			throw new ArgumentException($"Latent buffer must hold a non-empty multiple of {Channels} values.", nameof(values));
		// Loop 18 fix: non-finite texels are refused at the buffer as well (R33), not only at Forward.
		for (int i = 0; i < values.Length; i++) {
			if (!double.IsFinite(values[i])) throw new ArgumentException("Latent buffer values must be finite (R33).", nameof(values));
		}
		DecoderId = decoderId;
		data = (double[])values.Clone();
	}

	public double[] ReadTexel(int texel) {
		if (texel < 0 || texel >= TexelCount)
			throw new ArgumentOutOfRangeException(nameof(texel), texel, "Texel index out of range.");
		var result = new double[Channels];
		Array.Copy(data, texel * Channels, result, 0, Channels);
		return result;
	}

	public double[] ToArray() => (double[])data.Clone();

	/// <summary>
	/// Weighted blend of two latent buffers. Throws NeuMatExDecoderMismatchException when decoder ids differ
	/// (spec T2: refuse mixing latent buffers across decoder ids, fail loudly).
	/// </summary>
	public static NeuMatExLatentBuffer Blend(NeuMatExLatentBuffer a, NeuMatExLatentBuffer b, double weightA, double weightB) {
		if (a == null) throw new ArgumentNullException(nameof(a));
		if (b == null) throw new ArgumentNullException(nameof(b));
		NeuMatExDecoderGuard.RequireSameId(a.DecoderId, b.DecoderId, "Blend");
		if (a.data.Length != b.data.Length)
			throw new ArgumentException("Latent buffers must have the same texel count to blend.");
		var outValues = new double[a.data.Length];
		for (int i = 0; i < outValues.Length; i++) outValues[i] = weightA * a.data[i] + weightB * b.data[i];
		return new NeuMatExLatentBuffer(a.DecoderId, outValues);
	}
}

}
