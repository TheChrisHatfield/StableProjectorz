using NUnit.Framework;
using spz.NeuMatEx;

public sealed class NeuMatExViewportBindPlanContractTests {

	[Test]
	public void WorkerPreview_PreferredAndLabelled() {
		NeuMatExViewportBindPlan p = NeuMatExViewportBindPlanner.Resolve(true, true);
		Assert.That(p.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeWorkerPreview));
		Assert.That(p.Caption, Is.EqualTo("worker preview"));
	}

	[Test]
	public void BaseColorOnly_WhenNoWorkerPreview() {
		NeuMatExViewportBindPlan p = NeuMatExViewportBindPlanner.Resolve(false, true);
		Assert.That(p.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeBaseColor));
		Assert.That(p.Caption, Is.EqualTo("base color"));
	}

	[Test]
	public void NothingAvailable_NoCaption() {
		NeuMatExViewportBindPlan p = NeuMatExViewportBindPlanner.Resolve(false, false);
		Assert.That(p.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeNone));
		Assert.That(p.Caption, Is.Empty);
	}

	[Test]
	public void NeverClaimsNeuralPathTrace_AndCaptionsAvoidForbidden() {
		foreach (bool w in new[] { true, false }) {
			foreach (bool b in new[] { true, false }) {
				NeuMatExViewportBindPlan p = NeuMatExViewportBindPlanner.Resolve(w, b);
				Assert.That(p.ClaimsNeuralPathTrace, Is.False);
				Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(p.Caption), Is.False, p.Caption);
			}
		}
	}
}
