using System;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Frame-budget scheduler for the mesh/texture EXPORT pipeline, modeled on
	/// <see cref="PaintUndo_Scheduler"/>: an EWMA hitch proxy over <c>Time.deltaTime</c>
	/// plus Thompson sampling over discrete per-frame budget arms. It answers one
	/// question each frame — "how many milliseconds of blocking export work may I do
	/// this frame before yielding?" — so a long export (dilation blits, GPU readback,
	/// PNG encode, file writes) is spread across frames instead of freezing the app on
	/// a single frame (the blue "spinning wheel" the user reported).
	///
	/// Semantics mirror the paint restore budget: pick an arm via Thompson, size the
	/// budget from that arm × session workload × LAVD-style aging minus a hitch penalty,
	/// then reward the arm when the observed hitch stayed small while real work happened.
	/// Kept as a plain C# class (no Unity lifecycle) so it can be driven from any export
	/// coroutine and unit-tested in EditMode.
	/// </summary>
	public class ExportFrameScheduler {

		public float baseBudgetMs = 4f;
		public float minBudgetMs = 1.5f;
		public float maxBudgetMs = 12f;

		/// <summary>Max discrete work units (slices/textures) processed in one frame before a forced yield.</summary>
		public int minUnitsPerFrame = 1;
		public int maxUnitsPerFrame = 6;

		/// <summary>Aging so a stalled export cannot starve forever: budget grows the longer the session runs.</summary>
		public float agingBoostPerSecond = 0.4f;
		public float agingMaxMultiplier = 4f;

		public ExportBudgetPolicy budgetPolicy = ExportBudgetPolicy.Thompson;

		/// <summary>Bernoulli success: hitch below this (ms) AND at least one unit processed this frame.</summary>
		public float thompsonSuccessHitchMs = 10f;

		public int contextBucketCount = 6;

		/// <summary>Reference pixels (~one 1K texture). Heavier per-unit loads tighten batching / widen time budget.</summary>
		public float referencePixelsPerUnit = 1024f * 1024f;

		public enum ExportBudgetPolicy { FixedMiddle, Thompson }

		const int ArmCount = 3;
		static readonly float[] ArmBudgetMul = { 0.6f, 1f, 1.5f };

		float _ewmaHitchMs;
		float _ewmaAlpha = 0.18f;
		float _sessionStartedRealtime;
		int _lastArm = 1;

		int _contextBucket;
		double[,] _thompsonAlpha;
		double[,] _thompsonBeta;

		float _sessionUnitCapMul = 1f;
		float _sessionBaseBudgetMul = 1f;
		float _sessionMaxBudgetMul = 1f;

		public long LastSessionTotalPixels { get; private set; }
		public float LastSessionComplexity01 { get; private set; }
		public int LastArm => _lastArm;
		public float EwmaHitchMs => _ewmaHitchMs;
		public int ContextBucket => _contextBucket;

		bool UseAdaptive => budgetPolicy == ExportBudgetPolicy.Thompson;

		void EnsureBucketArrays() {
			if (_thompsonAlpha != null && _thompsonAlpha.GetLength(0) == contextBucketCount) return;
			_thompsonAlpha = new double[contextBucketCount, ArmCount];
			_thompsonBeta = new double[contextBucketCount, ArmCount];
			for (int b = 0; b < contextBucketCount; b++)
				for (int a = 0; a < ArmCount; a++) {
					_thompsonAlpha[b, a] = 1;
					_thompsonBeta[b, a] = 1;
				}
		}

		/// <summary>Total pixel load and a normalized complexity for one workload (same shape as paint's EvaluateWorkload).</summary>
		public static void EvaluateWorkload(int width, int height, int unitCount, float referencePixelsPerUnit,
			out long totalPixels, out float complexity01, out float totalLoad) {
			width = Mathf.Max(1, width);
			height = Mathf.Max(1, height);
			unitCount = Mathf.Max(1, unitCount);
			totalPixels = (long)width * height * unitCount;
			totalLoad = totalPixels / Mathf.Max(1f, referencePixelsPerUnit);
			// log-scaled: 1 unit @ ref → ~0; big 4K/many-UDIM loads → ~1.
			complexity01 = Mathf.Clamp01(Mathf.Log10(Mathf.Max(1f, totalLoad)) / 3f);
		}

		public static int QuantizeContextBucket(float complexity01, int unitCount, int bucketCount) {
			bucketCount = Mathf.Max(1, bucketCount);
			int b = Mathf.FloorToInt(Mathf.Clamp01(complexity01) * (bucketCount - 1) + 0.5f);
			return Mathf.Clamp(b, 0, bucketCount - 1);
		}

		/// <summary>Begin a new export budget session; scales per-frame caps from resolution × unit count.</summary>
		public void BeginSession(int width, int height, int unitCount) {
			_sessionStartedRealtime = Time.realtimeSinceStartup;
			_ewmaHitchMs = 0f;

			if (width <= 0 || height <= 0 || unitCount <= 0) {
				_sessionUnitCapMul = 1f;
				_sessionBaseBudgetMul = 1f;
				_sessionMaxBudgetMul = 1f;
				_lastArm = 1;
				_contextBucket = 0;
				return;
			}

			EvaluateWorkload(width, height, unitCount, referencePixelsPerUnit, out long totalPixels, out float complexity01, out float totalLoad);
			LastSessionTotalPixels = totalPixels;
			LastSessionComplexity01 = complexity01;
			_contextBucket = QuantizeContextBucket(complexity01, unitCount, contextBucketCount);

			_sessionUnitCapMul = 1f / Mathf.Max(0.25f, Mathf.Sqrt(Mathf.Max(1f, totalLoad / 4f)));
			_sessionUnitCapMul = Mathf.Clamp(_sessionUnitCapMul, 0.25f, 1f);

			_sessionBaseBudgetMul = Mathf.Lerp(1f, 1.5f, complexity01);
			_sessionMaxBudgetMul = Mathf.Lerp(1f, 1.7f, complexity01);
			_ewmaAlpha = Mathf.Lerp(0.14f, 0.24f, complexity01);
			_lastArm = complexity01 > 0.42f ? 0 : 1;
		}

		public void ObserveFrame(float deltaTime) {
			float hitch = Mathf.Max(0f, (deltaTime - (1f / 60f)) * 1000f);
			_ewmaHitchMs = Mathf.Lerp(_ewmaHitchMs, hitch, _ewmaAlpha);
		}

		float AgingMultiplier() {
			float waited = Time.realtimeSinceStartup - _sessionStartedRealtime;
			return Mathf.Min(agingMaxMultiplier, 1f + waited * agingBoostPerSecond);
		}

		/// <summary>Call once per frame before <see cref="GetFrameBudget"/>; picks the bandit arm for this tick.</summary>
		public void BeginTick(float deltaTime) {
			ObserveFrame(deltaTime);
			if (!UseAdaptive) {
				_lastArm = 1;
				return;
			}
			EnsureBucketArrays();
			int b = Mathf.Clamp(_contextBucket, 0, _thompsonAlpha.GetLength(0) - 1);
			int best = 0;
			double bestSample = double.NegativeInfinity;
			for (int a = 0; a < ArmCount; a++) {
				double s = SampleBeta01(_thompsonAlpha[b, a], _thompsonBeta[b, a]);
				if (s > bestSample) {
					bestSample = s;
					best = a;
				}
			}
			_lastArm = best;
		}

		/// <summary>Reward the arm picked in <see cref="BeginTick"/> from observed frame hitch and whether work happened.</summary>
		public void RegisterObservation(float hitchMs, int unitsProcessed) {
			if (!UseAdaptive) return;
			EnsureBucketArrays();
			int a = Mathf.Clamp(_lastArm, 0, ArmCount - 1);
			int b = Mathf.Clamp(_contextBucket, 0, _thompsonAlpha.GetLength(0) - 1);
			bool success = hitchMs < thompsonSuccessHitchMs && unitsProcessed > 0;
			if (success) _thompsonAlpha[b, a] += 1;
			else _thompsonBeta[b, a] += 1;
		}

		/// <summary>How much blocking work is allowed this frame: a wall-clock ms budget and a hard unit cap.</summary>
		public void GetFrameBudget(int unitsRemaining, out float budgetMs, out int maxUnits) {
			float aging = AgingMultiplier();
			float mul = UseAdaptive ? ArmBudgetMul[_lastArm] : 1f;
			float maxBudgetCap = maxBudgetMs * _sessionMaxBudgetMul;
			budgetMs = Mathf.Clamp(baseBudgetMs * _sessionBaseBudgetMul * mul * aging - _ewmaHitchMs * 0.25f, minBudgetMs, maxBudgetCap);
			int capUnits = Mathf.Max(minUnitsPerFrame, Mathf.RoundToInt(maxUnitsPerFrame * _sessionUnitCapMul));
			maxUnits = Mathf.Clamp(Mathf.RoundToInt(capUnits * aging * mul), minUnitsPerFrame, capUnits);
			if (unitsRemaining >= 0 && unitsRemaining < maxUnits) maxUnits = Mathf.Max(0, unitsRemaining);
		}

		static double SampleBeta01(double alpha, double beta) {
			double x = SampleGammaMT(Math.Max(1e-6, alpha));
			double y = SampleGammaMT(Math.Max(1e-6, beta));
			return x / (x + y);
		}

		static double SampleGammaMT(double shape) {
			if (shape < 1e-9) return 0;
			if (shape < 1)
				return SampleGammaMT(1 + shape) * Math.Pow(UnityEngine.Random.value + 1e-10, 1 / shape);

			double d = shape - 1 / 3.0;
			double c = 1 / Math.Sqrt(9 * d);
			while (true) {
				double x = SampleStdNormal();
				double v = 1 + c * x;
				if (v <= 0) continue;
				v = v * v * v;
				double u = UnityEngine.Random.value;
				if (u < 1 - 0.0331 * x * x * x * x)
					return d * v;
				if (Math.Log(u) < 0.5 * x * x + d * (1 - v + Math.Log(v)))
					return d * v;
			}
		}

		static double SampleStdNormal() {
			double u1 = UnityEngine.Random.value + 1e-10;
			double u2 = UnityEngine.Random.value + 1e-10;
			return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(Math.PI * 2 * u2);
		}
	}
}
