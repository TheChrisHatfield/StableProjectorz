using System;
using System.Collections.Generic;

namespace spz {

	/// <summary>
	/// Overall projection for a multi-file download whose total file count may be unknown.
	/// Posterior-predictive bootstrap: with no announced count, unseen files ~ Poisson(lambda) where
	/// lambda ~ Gamma(n, 1) and n is the number of files seen so far. Each unseen file's size is resampled
	/// from the observed sizes. The percentile band over many samples gives low / mid / high.
	/// When the backend announces a total, unseen = announced - seen (no count uncertainty, only size uncertainty).
	/// When the backend states its own size estimate (e.g. "~14GB total" from the install capture), that figure is
	/// a prior: each sample's total is at least the prior, drawn within +/-10% of it.
	/// Pure C# (no UnityEngine) so it can be tested in EditMode.
	/// </summary>
	public static class DownloadProjection {
		public const int SampleCount = 400;
		const int MaxUnseen = 1000;
		/// <summary>Highest fraction returned while the projection is still running (completion is reported elsewhere).</summary>
		public const double MaxDisplayFraction = 0.99;

		/// <summary>Band around the backend's stated total (+/-10%).</summary>
		const double PriorSpread = 0.10;

		/// <param name="files">Per file: [doneMB, totalMB]. Empty or zero-total gives zeros.</param>
		/// <param name="announcedCount">Total file count from the backend, or 0 when unknown.</param>
		/// <param name="seed">Fixed seed so the same inputs give the same band every frame.</param>
		public static void Estimate(IList<double[]> files, int announcedCount, int seed, out float low, out float mid, out float high){
			Estimate(files, announcedCount, 0.0, seed, out low, out mid, out high);
		}

		/// <param name="expectedTotalMB">Backend's own total size estimate in MB, or 0 when unknown.</param>
		public static void Estimate(IList<double[]> files, int announcedCount, double expectedTotalMB, int seed, out float low, out float mid, out float high){
			low = 0f; mid = 0f; high = 0f;
			double done;
			double[] totals = SampleTotalsMB(files, announcedCount, expectedTotalMB, seed, out done);
			if(totals == null){ return; }
			var samples = new double[totals.Length];
			for(int s = 0; s < totals.Length; s++){
				// Cap below 100%: the label rounds to whole percent, so 99.9 would read as "100%".
				samples[s] = Math.Min(MaxDisplayFraction, done / totals[s]);
			}
			Array.Sort(samples);
			low = (float)Percentile(samples, 0.05);
			mid = (float)Percentile(samples, 0.50);
			high = (float)Percentile(samples, 0.95);
		}

		/// <summary>
		/// Projected TOTAL megabytes across all files (done + unseen estimate), as a percentile band.
		/// The remaining-time estimate uses remaining = total - done. Same sampler as <see cref="Estimate"/>.
		/// </summary>
		public static void EstimateTotalMB(IList<double[]> files, int announcedCount, int seed, out double low, out double mid, out double high){
			EstimateTotalMB(files, announcedCount, 0.0, seed, out low, out mid, out high);
		}

		public static void EstimateTotalMB(IList<double[]> files, int announcedCount, double expectedTotalMB, int seed, out double low, out double mid, out double high){
			low = 0; mid = 0; high = 0;
			double done;
			double[] totals = SampleTotalsMB(files, announcedCount, expectedTotalMB, seed, out done);
			if(totals == null){ return; }
			Array.Sort(totals);
			low = Percentile(totals, 0.05);
			mid = Percentile(totals, 0.50);
			high = Percentile(totals, 0.95);
		}

		/// <summary>
		/// One projected total (MB) per sample. Returns null when there is nothing to project.
		/// The random draws for unseen files are the same as before the prior existed, so calls with
		/// expectedTotalMB = 0 give the same results as the original sampler.
		/// </summary>
		static double[] SampleTotalsMB(IList<double[]> files, int announcedCount, double expectedTotalMB, int seed, out double done){
			done = 0;
			if(files == null || files.Count == 0){ return null; }
			int n = files.Count;
			double total = 0;
			for(int i = 0; i < n; i++){
				done += files[i][0];
				total += files[i][1];
			}
			if(total <= 0){ return null; }

			var rng = new Random(seed);
			bool announced = announcedCount > 0;
			bool hasPrior = expectedTotalMB > 0;
			var totals = new double[SampleCount];
			for(int s = 0; s < SampleCount; s++){
				// Unknown total: the multi-file gate means at least one more file is coming, so unseen >= 1.
				int unseen = announced
					? Math.Max(0, announcedCount - n)
					: 1 + SamplePoisson(SampleGamma(n, rng), rng);
				unseen = Math.Min(unseen, MaxUnseen);
				double extra = 0;
				for(int u = 0; u < unseen; u++){
					extra += files[rng.Next(n)][1];
				}
				double t = total + extra;
				if(hasPrior){
					// The backend's stated size is the best prior for the whole set. Never project below what is seen.
					double prior = expectedTotalMB * (1.0 - PriorSpread + 2.0 * PriorSpread * rng.NextDouble());
					t = Math.Max(t, prior);
				}
				totals[s] = t;
			}
			return totals;
		}

		/// <summary>Gamma(shape, 1) for integer shape: sum of shape exponentials.</summary>
		static double SampleGamma(int shape, Random rng){
			double g = 0;
			for(int k = 0; k < shape; k++){ g += -Math.Log(1.0 - rng.NextDouble()); }
			return g;
		}

		/// <summary>Poisson draw. Knuth for small lambda, normal approximation for large.</summary>
		static int SamplePoisson(double lambda, Random rng){
			if(lambda <= 0){ return 0; }
			if(lambda > 30){
				double u1 = 1.0 - rng.NextDouble();
				double u2 = rng.NextDouble();
				double z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
				return Math.Max(0, (int)Math.Round(lambda + Math.Sqrt(lambda) * z));
			}
			double limit = Math.Exp(-lambda);
			int k = 0;
			double p = 1.0;
			do {
				k++;
				p *= rng.NextDouble();
			} while (p > limit);
			return k - 1;
		}

		/// <summary>
		/// Seconds left from a two-point progress slope: (1 - current) / speed, speed = (p1 - p0) / (t1 - t0).
		/// Returns false when the window is shorter than <paramref name="minSeconds"/> or shows no forward progress.
		/// </summary>
		public static bool TryLinearSecondsLeft(double t0, double p0, double t1, double p1, double current, double minSeconds, out double seconds){
			seconds = 0;
			double dt = t1 - t0;
			double dp = p1 - p0;
			if(dt < minSeconds || dt <= 0 || dp <= 0){ return false; }
			double remaining = 1.0 - current;
			if(remaining <= 0){ seconds = 0; return true; }
			seconds = remaining / (dp / dt);
			return true;
		}

		/// <summary>Linear-interpolated percentile of an already sorted array.</summary>
		static double Percentile(double[] sorted, double p){
			double idx = p * (sorted.Length - 1);
			int lo = (int)Math.Floor(idx);
			int hi = (int)Math.Ceiling(idx);
			if(lo == hi){ return sorted[lo]; }
			double t = idx - lo;
			return sorted[lo] * (1 - t) + sorted[hi] * t;
		}
	}
}
