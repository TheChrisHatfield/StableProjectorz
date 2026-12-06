using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T9 Unity Profiler probe contract. The profiler reading is per-process, not device-wide,
// so it MUST NOT set PeakMeasured (R60). Real reads are checked for shape only, never for a GB figure.
public sealed class NeuMatExVramProbeUnityProfilerContractTests {

	[Test]
	public void Probe_IsNotDeviceWide() {
		var p = new NeuMatExVramProbeUnityProfiler();
		Assert.That(p.Name, Is.EqualTo("unity_profiler"));
		Assert.That(p.DeviceWide, Is.False);
	}

	[Test]
	public void Probe_ReturnsNonNegativeBytes_OrReportsError() {
		var p = new NeuMatExVramProbeUnityProfiler();
		bool ok = p.TryReadUsedBytes(out long bytes, out string error);
		if (ok) {
			Assert.That(bytes, Is.GreaterThanOrEqualTo(0));
			Assert.That(error, Is.Null);
		} else {
			Assert.That(error, Is.Not.Null.And.Not.Empty);
		}
	}

	[Test]
	public void ProfilerSample_RecordedButPeakStaysUnmeasured() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new INeuMatExVramProbe[] {
			new NeuMatExVramProbeUnityProfiler()
		});
		Assert.That(r.PeakMeasured, Is.False, "per-process profiler reading MUST NOT set device-wide peak");
		Assert.That(r.PeakBytes, Is.Null);
		Assert.That(r.PeakStatus, Is.EqualTo(NeuMatExDeviceGate.PeakStatusUnmeasured));
		Assert.That(r.SampleCount, Is.EqualTo(0));
		Assert.That(r.NonDeviceWideCount, Is.EqualTo(1));
	}
}
