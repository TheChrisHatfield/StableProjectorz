using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T9 NVML probe contract (R60). Pure decode is checked with fixtures; the live read is checked
// only for consistency (a real sample sets PeakMeasured; a failed read leaves it false). No GB figures are asserted.
public sealed class NeuMatExVramProbeNvmlContractTests {

	[Test]
	public void Probe_IsDeviceWide_NamedNvml() {
		var p = new NeuMatExVramProbeNvml();
		Assert.That(p.Name, Is.EqualTo("nvml"));
		Assert.That(p.DeviceWide, Is.True);
		Assert.That(NeuMatExVramProbeNvml.DeviceIndex, Is.EqualTo(0u));
	}

	[Test]
	public void Decode_Success_ReturnsUsedBytes() {
		bool ok = NeuMatExVramProbeNvml.TryDecode(0, 1234, 5678, out long used, out string err);
		Assert.That(ok, Is.True, err);
		Assert.That(used, Is.EqualTo(1234L));
	}

	[Test]
	public void Decode_NvmlError_Rejected() {
		bool ok = NeuMatExVramProbeNvml.TryDecode(999, 1, 2, out long used, out string err);
		Assert.That(ok, Is.False);
		Assert.That(used, Is.EqualTo(0L));
		Assert.That(err, Does.Contain("rc=999"));
	}

	[Test]
	public void Decode_ZeroTotal_Rejected() {
		bool ok = NeuMatExVramProbeNvml.TryDecode(0, 0, 0, out _, out string err);
		Assert.That(ok, Is.False);
		Assert.That(err, Does.Contain("zero total"));
	}

	[Test]
	public void Decode_UsedAboveTotal_Rejected() {
		bool ok = NeuMatExVramProbeNvml.TryDecode(0, 10, 5, out _, out string err);
		Assert.That(ok, Is.False);
		Assert.That(err, Does.Contain("used > total"));
	}

	[Test]
	public void LiveRead_ConsistentWithSamplerPeakFlag() {
		var p = new NeuMatExVramProbeNvml();
		bool ok = p.TryReadUsedBytes(out long bytes, out string err);
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new INeuMatExVramProbe[] { p });
		if (ok) {
			Assert.That(bytes, Is.GreaterThanOrEqualTo(0));
			Assert.That(r.PeakMeasured, Is.True, "a real device sample MUST set PeakMeasured");
			Assert.That(r.PeakBytes, Is.EqualTo((long?)bytes));
		} else {
			Assert.That(err, Is.Not.Null.And.Not.Empty);
			Assert.That(r.PeakMeasured, Is.False, "no device sample MUST leave PeakMeasured false");
			Assert.That(r.PeakBytes, Is.Null);
		}
	}
}
