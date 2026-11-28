using NUnit.Framework;
using spz;

// Behavioral contract for the export frame-budget scheduler (mirror of PaintUndo_Scheduler):
// budgets stay bounded, workload scales the session, a growing hitch shrinks the budget, and the
// Thompson observation path is exercised without throwing.
public sealed class ExportFrameSchedulerContractTests {

	[Test]
	public void Budget_StaysWithinConfiguredBounds() {
		var s = new ExportFrameScheduler { budgetPolicy = ExportFrameScheduler.ExportBudgetPolicy.FixedMiddle };
		s.BeginSession(1024, 1024, 4);
		s.BeginTick(1f / 60f);
		s.GetFrameBudget(100, out float ms, out int units);
		Assert.That(ms, Is.GreaterThanOrEqualTo(s.minBudgetMs - 0.001f), "budget must not drop below min");
		Assert.That(ms, Is.LessThanOrEqualTo(s.maxBudgetMs * 2f), "budget must respect the max cap (× session mul)");
		Assert.That(units, Is.GreaterThanOrEqualTo(s.minUnitsPerFrame), "must always allow at least one unit");
		Assert.That(units, Is.LessThanOrEqualTo(s.maxUnitsPerFrame), "unit cap must not exceed configured max");
	}

	[Test]
	public void UnitsRemaining_CapsMaxUnits() {
		var s = new ExportFrameScheduler();
		s.BeginSession(512, 512, 10);
		s.BeginTick(1f / 60f);
		s.GetFrameBudget(1, out _, out int units);
		Assert.That(units, Is.LessThanOrEqualTo(1), "only one unit remaining → cap must clamp to it");
	}

	[Test]
	public void EvaluateWorkload_MonotonicInSize() {
		ExportFrameScheduler.EvaluateWorkload(512, 512, 1, 1024f * 1024f, out _, out float cLow, out float loadLow);
		ExportFrameScheduler.EvaluateWorkload(4096, 4096, 8, 1024f * 1024f, out _, out float cHigh, out float loadHigh);
		Assert.That(loadHigh, Is.GreaterThan(loadLow), "larger 4K/many-UDIM workload must report more load");
		Assert.That(cHigh, Is.GreaterThanOrEqualTo(cLow), "complexity must be non-decreasing in load");
	}

	[Test]
	public void QuantizeContextBucket_InRange() {
		for (int i = 0; i <= 10; i++) {
			float c = i / 10f;
			int b = ExportFrameScheduler.QuantizeContextBucket(c, 4, 6);
			Assert.That(b, Is.InRange(0, 5), "bucket must stay inside [0, bucketCount-1]");
		}
	}

	[Test]
	public void HitchPenalty_LowersBudget() {
		var clean = new ExportFrameScheduler { budgetPolicy = ExportFrameScheduler.ExportBudgetPolicy.FixedMiddle };
		clean.BeginSession(1024, 1024, 4);
		clean.BeginTick(1f / 60f);
		clean.GetFrameBudget(100, out float cleanMs, out _);

		var hitchy = new ExportFrameScheduler { budgetPolicy = ExportFrameScheduler.ExportBudgetPolicy.FixedMiddle };
		hitchy.BeginSession(1024, 1024, 4);
		for (int i = 0; i < 60; i++) hitchy.ObserveFrame(0.05f); // 50ms frames → sustained hitch
		hitchy.GetFrameBudget(100, out float hitchyMs, out _);

		Assert.That(hitchy.EwmaHitchMs, Is.GreaterThan(5f), "sustained slow frames must raise the EWMA hitch proxy");
		Assert.That(hitchyMs, Is.LessThanOrEqualTo(cleanMs + 0.001f), "a hitching app must get a smaller per-frame budget");
	}

	[Test]
	public void ThompsonObservationPath_DoesNotThrow() {
		var s = new ExportFrameScheduler(); // default Thompson
		s.BeginSession(2048, 2048, 4);
		for (int i = 0; i < 40; i++) {
			s.BeginTick(1f / 60f);
			s.GetFrameBudget(100, out _, out _);
			s.RegisterObservation(2f, 3); // low hitch + real work = Bernoulli success
		}
		Assert.That(s.LastArm, Is.InRange(0, 2), "arm index stays valid after many Thompson updates");
	}
}
