using System;
using System.Text;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV extract fingerprint registry (R59). Fixtures only; no real G-buffers are produced here.
public sealed class NeuMatExExtractRegistryContractTests {

	[SetUp]
	public void Clear() { NeuMatExExtractRegistry.ClearAll(); }

	[TearDown]
	public void ClearAfter() { NeuMatExExtractRegistry.ClearAll(); }

	[Test]
	public void Fingerprint_KnownSha256Vector_Abc() {
		string fp = NeuMatExExtractRegistry.Fingerprint(Encoding.UTF8.GetBytes("abc"));
		Assert.That(fp, Is.EqualTo("sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
	}

	[Test]
	public void Fingerprint_EmptyBytes_Throws() {
		Assert.Throws<ArgumentException>(() => NeuMatExExtractRegistry.Fingerprint(new byte[0]));
		Assert.Throws<ArgumentException>(() => NeuMatExExtractRegistry.Fingerprint(null));
	}

	[Test]
	public void Register_BareHex_Throws() {
		Assert.Throws<ArgumentException>(() => NeuMatExExtractRegistry.Register(
			"ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
	}

	[Test]
	public void Registry_EmptyByDefault_NothingRegistered() {
		Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0));
		string fp = NeuMatExExtractRegistry.Fingerprint(Encoding.UTF8.GetBytes("abc"));
		Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.False);
	}

	[Test]
	public void Register_ThenIsRegistered_ClearAll_Removes() {
		string fp = NeuMatExExtractRegistry.Fingerprint(Encoding.UTF8.GetBytes("abc"));
		NeuMatExExtractRegistry.Register(fp);
		Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.True);
		NeuMatExExtractRegistry.ClearAll();
		Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.False);
	}

	[Test]
	public void IsRegistered_NullOrEmpty_False() {
		Assert.That(NeuMatExExtractRegistry.IsRegistered(null), Is.False);
		Assert.That(NeuMatExExtractRegistry.IsRegistered(string.Empty), Is.False);
	}

	[Test]
	public void LiveExtracts_RegisterNothing_BecauseNoOutputProduced() {
		// LMRM and paper extract stop at bind/lock (InferComplete=false). Nothing may be registered from them.
		var lmrm = NeuMatExLmrmExtract.LockLayout(new NeuMatExLmrmJob {
			Kind = "extract",
			Profile = "mvp",
			DecoderLayout = NeuMatExDecoderLayout.MvpLmrm,
			ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive
		});
		Assert.That(lmrm.Ok, Is.True, lmrm.Error);
		Assert.That(lmrm.InferComplete, Is.False);
		Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0));
	}
}
