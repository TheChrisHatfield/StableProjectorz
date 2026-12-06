using System;
using System.Security.Cryptography;

// NeuMatEx_REV Path A prerequisite: frozen A.4 three-net (R72, R208 widths, R209 freeze).
//
// Fidelity:
//  - Widths 4x64 eval / 3x64 albedo / 2x32 sample: paper-specified A.4 (R72).
//  - Weights are seeded random, untrained (R117). hash_scope=a4_three_net hashes ALL three (R51, R205).
//  - This is NOT R208 train and NOT path_c Table 5 (R212). decoder_layout=a4_extract.
//  - Sampling net exists so decoder_id is three-net; Path A MUST NOT put it in the bake loss (R30 footnote 2).

namespace spz.NeuMatEx {

public enum NeuMatExThreeNetLayout {
	A4Extract,
	Table5TrmBasis
}

public sealed class NeuMatExThreeNetBackend : INeuMatExBoundDecoder {
	public const string ArchTagA4 = "a4-three-net-v0";
	public const string ArchTagTable5 = "table5-three-net-v0";
	public const string DecoderLayout = "a4_extract";
	public const string DecoderLayoutTable5 = "table5_trm_basis";
	public const int SampleHiddenLayers = 2;
	public const int SampleWidth = 32;
	public const int AlbedoHiddenLayersA4 = 3;
	public const int AlbedoHiddenLayersTable5 = 4;
	public const int AlbedoWidth = 64;

	readonly NeuMatExEvalDecoder eval;
	readonly double[][] sampleW;
	readonly double[][] sampleB;
	readonly double[][] albedoW;
	readonly double[][] albedoB;
	int sampleForwardCalls;

	public string DecoderId { get; private set; }
	public string HashScope { get; }
	public string LayoutName { get; }
	public string ArchTag { get; }
	public NeuMatExThreeNetLayout Layout { get; }
	public int Seed { get; }
	public int AlbedoHiddenLayers { get; }
	public int AlbedoOutputDim { get; }
	public int SampleOutputDim { get; }
	public string Fingerprint => DecoderId;
	public int SampleForwardCalls => sampleForwardCalls;
	public NeuMatExEvalDecoder Eval => eval;

	public NeuMatExThreeNetBackend(int seed) : this(seed, NeuMatExThreeNetLayout.A4Extract) { }

	/// <summary>T10 stub: Table 5 widths, untrained (R117). Not a paper Table 5 decoder.</summary>
	public static NeuMatExThreeNetBackend CreateTable5(int seed) =>
		new NeuMatExThreeNetBackend(seed, NeuMatExThreeNetLayout.Table5TrmBasis);

	public NeuMatExThreeNetBackend(int seed, NeuMatExThreeNetLayout layout) {
		Seed = seed;
		Layout = layout;
		bool table5 = layout == NeuMatExThreeNetLayout.Table5TrmBasis;
		ArchTag = table5 ? ArchTagTable5 : ArchTagA4;
		LayoutName = table5 ? DecoderLayoutTable5 : DecoderLayout;
		HashScope = table5
			? NeuMatExDecoderGuard.HashScopeTable5ThreeNet
			: NeuMatExDecoderGuard.HashScopeA4ThreeNet;
		eval = new NeuMatExEvalDecoder(seed);
		AlbedoHiddenLayers = table5 ? AlbedoHiddenLayersTable5 : AlbedoHiddenLayersA4;
		AlbedoOutputDim = table5 ? 4 : 3;
		SampleOutputDim = 2;
		AllocMlp(NeuMatExEvalDecoder.InputDim, SampleWidth, SampleHiddenLayers, SampleOutputDim, seed + 1009, out sampleW, out sampleB);
		AllocMlp(NeuMatExEvalDecoder.InputDim, AlbedoWidth, AlbedoHiddenLayers, AlbedoOutputDim, seed + 2017, out albedoW, out albedoB);
		DecoderId = HashAll();
	}

	public NeuMatExEvalOutput EvalForward(double[] latent6, NeuMatExVec3 wi, NeuMatExVec3 wo) =>
		eval.Forward(latent6, wi, wo);

	/// <summary>Exists for hash_scope completeness. Path A bake must not call this (R209).</summary>
	public double[] SampleForward(double[] input) {
		RequireThreeNetInput(input);
		sampleForwardCalls++;
		return ForwardMlp(input, sampleW, sampleB, exponentialHidden: false);
	}

	public double[] AlbedoForward(double[] input) =>
		ForwardMlp(RequireThreeNetInput(input), albedoW, albedoB, exponentialHidden: false);

	// Loop 34 (b9): ForwardMlp takes layer 0's width from input.Length. A short input read the weight matrix with the
	// wrong stride and returned silent garbage. Require the packed R3 width and finite values, as the eval decoder does.
	static double[] RequireThreeNetInput(double[] input) {
		if (input == null) throw new ArgumentNullException(nameof(input));
		if (input.Length != NeuMatExEvalDecoder.InputDim)
			throw new ArgumentException("three-net input must be " + NeuMatExEvalDecoder.InputDim + " values (R3 packing).", nameof(input));
		for (int i = 0; i < input.Length; i++)
			if (!double.IsFinite(input[i])) throw new ArgumentException("three-net input values must be finite (R33).", nameof(input));
		return input;
	}

	public int SampleLayerCount => sampleW.Length;
	public int AlbedoLayerCount => albedoW.Length;
	public int SampleWeightCount(int layer) => sampleW[layer].Length;
	public int AlbedoWeightCount(int layer) => albedoW[layer].Length;

	public void AddSampleWeight(int layer, int index, double delta) => sampleW[layer][index] += delta;
	public void AddAlbedoWeight(int layer, int index, double delta) => albedoW[layer][index] += delta;

	public void Rehash() {
		eval.Rehash();
		DecoderId = HashAll();
	}

	public void CopyEvalWeights(out double[][] w, out double[][] b) => eval.CopyAllWeights(out w, out b);

	public void CopySampleWeights(out double[][] w, out double[][] b) {
		w = CloneLayers(sampleW);
		b = CloneLayers(sampleB);
	}

	public void CopyAlbedoWeights(out double[][] w, out double[][] b) {
		w = CloneLayers(albedoW);
		b = CloneLayers(albedoB);
	}

	public void LoadExported(
		double[][] evalW, double[][] evalB,
		double[][] sampleWeights, double[][] sampleBiases,
		double[][] albedoWeights, double[][] albedoBiases) {
		// Loop 34 (b9): the eval weights were loaded before the sample and albedo sidecars were checked. A corrupt
		// albedo sidecar left new eval weights under the old DecoderId. Snapshot first, and roll back on any failure.
		CopyEvalWeights(out double[][] evalW0, out double[][] evalB0);
		CopySampleWeights(out double[][] sampleW0, out double[][] sampleB0);
		CopyAlbedoWeights(out double[][] albedoW0, out double[][] albedoB0);
		try {
			eval.LoadAllWeights(evalW, evalB);
			LoadMlp(sampleW, sampleB, sampleWeights, sampleBiases, "sample");
			LoadMlp(albedoW, albedoB, albedoWeights, albedoBiases, "albedo");
		} catch {
			eval.LoadAllWeights(evalW0, evalB0);
			RestoreMlp(sampleW, sampleB, sampleW0, sampleB0);
			RestoreMlp(albedoW, albedoB, albedoW0, albedoB0);
			throw;
		}
		Rehash();
	}

	static void RestoreMlp(double[][] destW, double[][] destB, double[][] srcW, double[][] srcB) {
		for (int l = 0; l < destW.Length; l++) {
			Array.Copy(srcW[l], destW[l], srcW[l].Length);
			Array.Copy(srcB[l], destB[l], srcB[l].Length);
		}
	}

	static void LoadMlp(double[][] destW, double[][] destB, double[][] srcW, double[][] srcB, string net) {
		if (srcW == null || srcB == null)
			throw new ArgumentException(net + " sidecar layers missing (R205).");
		if (srcW.Length != destW.Length || srcB.Length != destB.Length)
			throw new ArgumentException(net + " sidecar layer count mismatch (R205).");
		for (int l = 0; l < destW.Length; l++) {
			if (srcW[l] == null || srcB[l] == null ||
			    srcW[l].Length != destW[l].Length || srcB[l].Length != destB[l].Length)
				throw new ArgumentException(net + " sidecar layer '" + l + "' is partial or corrupt (R205).");
			NeuMatExEvalDecoder.RequireFinite(srcW[l], net + ".w[" + l + "]");
			NeuMatExEvalDecoder.RequireFinite(srcB[l], net + ".b[" + l + "]");
			Array.Copy(srcW[l], destW[l], srcW[l].Length);
			Array.Copy(srcB[l], destB[l], srcB[l].Length);
		}
	}

	static double[][] CloneLayers(double[][] src) {
		var dst = new double[src.Length][];
		for (int i = 0; i < src.Length; i++) dst[i] = (double[])src[i].Clone();
		return dst;
	}

	string HashAll() {
		using (var sha = SHA256.Create()) {
			var tag = System.Text.Encoding.UTF8.GetBytes(ArchTag);
			int total = tag.Length;
			total += BytesOf(eval);
			total += BytesOf(sampleW, sampleB);
			total += BytesOf(albedoW, albedoB);
			var buffer = new byte[total];
			int o = 0;
			Buffer.BlockCopy(tag, 0, buffer, o, tag.Length);
			o += tag.Length;
			o = CopyEval(buffer, o);
			o = CopyNet(buffer, o, sampleW, sampleB);
			CopyNet(buffer, o, albedoW, albedoB);
			byte[] hash = sha.ComputeHash(buffer);
			return "sha256:" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
		}
	}

	int CopyEval(byte[] buffer, int offset) {
		string evalId = eval.EvalWeightFingerprint();
		var bytes = System.Text.Encoding.UTF8.GetBytes(evalId);
		Buffer.BlockCopy(bytes, 0, buffer, offset, bytes.Length);
		return offset + bytes.Length;
	}

	int BytesOf(NeuMatExEvalDecoder _) =>
		System.Text.Encoding.UTF8.GetByteCount(eval.EvalWeightFingerprint());

	static int BytesOf(double[][] w, double[][] b) {
		int n = 0;
		for (int l = 0; l < w.Length; l++) n += (w[l].Length + b[l].Length) * sizeof(double);
		return n;
	}

	static int CopyNet(byte[] buffer, int offset, double[][] w, double[][] b) {
		for (int l = 0; l < w.Length; l++) {
			Buffer.BlockCopy(w[l], 0, buffer, offset, w[l].Length * sizeof(double));
			offset += w[l].Length * sizeof(double);
			Buffer.BlockCopy(b[l], 0, buffer, offset, b[l].Length * sizeof(double));
			offset += b[l].Length * sizeof(double);
		}
		return offset;
	}

	static void AllocMlp(int input, int width, int hiddenLayers, int output, int seed,
		out double[][] w, out double[][] b) {
		int layers = hiddenLayers + 1;
		w = new double[layers][];
		b = new double[layers][];
		var rng = new SplitMix64((ulong)(uint)seed);
		for (int l = 0; l < layers; l++) {
			int inD = l == 0 ? input : width;
			int outD = l == layers - 1 ? output : width;
			double scale = 1.0 / Math.Sqrt(inD);
			w[l] = new double[inD * outD];
			b[l] = new double[outD];
			for (int i = 0; i < w[l].Length; i++) w[l][i] = rng.NextSymmetric(scale);
			for (int i = 0; i < b[l].Length; i++) b[l][i] = rng.NextSymmetric(scale);
		}
	}

	static double[] ForwardMlp(double[] input, double[][] w, double[][] b, bool exponentialHidden) {
		double[] h = input;
		for (int l = 0; l < w.Length; l++) {
			int inD = l == 0 ? input.Length : (w[l].Length / b[l].Length);
			int outD = b[l].Length;
			var next = new double[outD];
			bool hidden = l < w.Length - 1;
			for (int o = 0; o < outD; o++) {
				double s = b[l][o];
				int row = o * inD;
				for (int i = 0; i < inD; i++) s += w[l][row + i] * h[i];
				if (!hidden) next[o] = Math.Max(0.0, s);
				else if (exponentialHidden) next[o] = Math.Exp(Math.Max(-20.0, Math.Min(20.0, s)));
				else next[o] = Math.Max(0.0, s);
			}
			h = next;
		}
		return h;
	}

	sealed class SplitMix64 {
		ulong state;
		public SplitMix64(ulong seed) { state = seed; }
		public double NextSymmetric(double amplitude) {
			state += 0x9E3779B97F4A7C15UL;
			ulong z = state;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			z = z ^ (z >> 31);
			double unit = (z >> 11) * (1.0 / 9007199254740992.0);
			return (unit * 2.0 - 1.0) * amplitude;
		}
	}
}

}
