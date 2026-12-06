using System;
using System.Collections.Generic;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T9 sampler contract (R8 / R60 / R102 / R105). Probes here are test fixtures, not device readings.
// The unwired default MUST keep PeakMeasured=false.
public sealed class NeuMatExVramSampleContractTests {

	sealed class FixedProbe : INeuMatExVramProbe {
		public string Name { get; set; } = "fixture";
		public bool DeviceWide { get; set; } = true;
		public bool Ok { get; set; } = true;
		public long Bytes { get; set; }
		public bool TryReadUsedBytes(out long usedBytes, out string error) {
			usedBytes = Bytes;
			error = Ok ? null : "fixture failure";
			return Ok;
		}
	}

	[Test]
	public void UnwiredDefault_NoSample_PeakUnmeasured() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(NeuMatExVramSample.DefaultProbes());
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.PeakBytes, Is.Null);
		Assert.That(r.PeakStatus, Is.EqualTo(NeuMatExDeviceGate.PeakStatusUnmeasured));
		Assert.That(r.SampleCount, Is.EqualTo(0));
		Assert.That(r.Errors, Has.Length.EqualTo(1));
		Assert.That(r.Errors[0], Does.Contain("T9 open"));
	}

	[Test]
	public void NoProbes_PeakUnmeasured() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new INeuMatExVramProbe[0]);
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.PeakBytes, Is.Null);
	}

	[Test]
	public void NullProbes_PeakUnmeasured() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(null);
		Assert.That(r.PeakMeasured, Is.False);
	}

	[Test]
	public void DeviceWideSample_SetsMeasured_PeakIsMaxOfSamples() {
		var a = new FixedProbe { Name = "nvml", Bytes = 1000 };
		var b = new FixedProbe { Name = "dxgi", Bytes = 3000 };
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new INeuMatExVramProbe[] { a, b });
		Assert.That(r.PeakMeasured, Is.True);
		Assert.That(r.PeakBytes, Is.EqualTo(3000L));
		Assert.That(r.PeakStatus, Is.EqualTo("measured"));
		Assert.That(r.Source, Is.EqualTo("dxgi"));
		Assert.That(r.SampleCount, Is.EqualTo(2));
	}

	[Test]
	public void NonDeviceWideSample_DoesNotSetMeasured() {
		var p = new FixedProbe { Name = "unity_profiler", DeviceWide = false, Bytes = 5000 };
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new[] { p });
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.PeakBytes, Is.Null);
		Assert.That(r.NonDeviceWideCount, Is.EqualTo(1));
	}

	[Test]
	public void FailedProbe_IgnoredAndReported() {
		var bad = new FixedProbe { Name = "nvml", Ok = false };
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new[] { bad });
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.Errors[0], Does.Contain("fixture failure"));
	}

	[Test]
	public void NegativeBytes_Rejected() {
		var p = new FixedProbe { Name = "nvml", Bytes = -1 };
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(new[] { p });
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.Errors[0], Does.Contain("negative"));
	}

	[Test]
	public void MeasuredNotInventedFromPolicyCap() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(NeuMatExVramSample.DefaultProbes());
		Assert.That(r.PeakBytes.HasValue, Is.False, "policy cap MUST NOT be reported as a peak");
	}

	[Test]
	public void SequentialLoad_RequireMeasuredPeak_StillThrowsWhenUnmeasured() {
		NeuMatExVramSampleResult r = NeuMatExVramSample.Sample(NeuMatExVramSample.DefaultProbes());
		var seq = new NeuMatExSequentialLoadResult { Ok = true, PeakMeasured = r.PeakMeasured };
		Assert.Throws<ArgumentException>(() => NeuMatExSequentialLoad.RequireMeasuredPeak(seq));
	}
}
