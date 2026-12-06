using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV extract registry persist (R59 / R206). Project NeuMatEx/ folder only; temp dirs in tests.
public sealed class NeuMatExExtractRegistryPersistContractTests {

	string dir;

	[SetUp]
	public void Setup() {
		NeuMatExExtractRegistry.ClearAll();
		dir = Path.Combine(Path.GetTempPath(), "neumatex_reg_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExExtractRegistry.ClearAll();
		if (Directory.Exists(dir)) Directory.Delete(dir, true);
	}

	static string Fp(string s) => NeuMatExExtractRegistry.Fingerprint(Encoding.UTF8.GetBytes(s));

	// t9 loop 29: a registry file whose schema is a JSON object used to throw InvalidCastException out of Load,
	// and Save_MGR's project-load restore calls Load directly. Load must refuse with an Error.
	[Test]
	public void Q_Loop29_NonStringSchema_RefusesInsteadOfThrowing() {
		File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName),
			"{\"schema\": {\"x\": 1}, \"fingerprints\": []}");
		NeuMatExExtractRegistryPersistResult l = null;
		Assert.DoesNotThrow(() => l = NeuMatExExtractRegistryPersist.Load(dir));
		Assert.That(l.Ok, Is.False);
		Assert.That(l.Error, Is.Not.Empty);
	}

	[Test]
	public void SaveThenLoad_RoundTripsRegisteredFingerprints() {
		string fp = Fp("extract-a");
		NeuMatExExtractRegistry.Register(fp);
		NeuMatExExtractRegistryPersistResult s = NeuMatExExtractRegistryPersist.Save(dir);
		Assert.That(s.Ok, Is.True, s.Error);
		Assert.That(s.Count, Is.EqualTo(1));

		NeuMatExExtractRegistry.ClearAll();
		Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.False);
		NeuMatExExtractRegistryPersistResult l = NeuMatExExtractRegistryPersist.Load(dir);
		Assert.That(l.Ok, Is.True, l.Error);
		Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.True);
	}

	[Test]
	public void File_IsInsideProjectFolder_FixedName() {
		NeuMatExExtractRegistry.Register(Fp("extract-b"));
		NeuMatExExtractRegistryPersistResult s = NeuMatExExtractRegistryPersist.Save(dir);
		Assert.That(s.Ok, Is.True, s.Error);
		Assert.That(Path.GetDirectoryName(s.Path), Is.EqualTo(dir));
		Assert.That(Path.GetFileName(s.Path), Is.EqualTo(NeuMatExExtractRegistryPersist.FileName));
		Assert.That(File.Exists(s.Path), Is.True);
	}

	[Test]
	public void Save_NoFolder_FailsClosed() {
		NeuMatExExtractRegistryPersistResult s = NeuMatExExtractRegistryPersist.Save(string.Empty);
		Assert.That(s.Ok, Is.False);
		Assert.That(s.Error, Does.Contain("session-only"));
	}

	[Test]
	public void Save_MissingFolder_FailsClosed() {
		string missing = Path.Combine(dir, "does_not_exist");
		NeuMatExExtractRegistryPersistResult s = NeuMatExExtractRegistryPersist.Save(missing);
		Assert.That(s.Ok, Is.False);
		Assert.That(s.Error, Does.Contain("missing"));
	}

	[Test]
	public void Load_NoFile_IsOkAndEmpty() {
		NeuMatExExtractRegistryPersistResult l = NeuMatExExtractRegistryPersist.Load(dir);
		Assert.That(l.Ok, Is.True, l.Error);
		Assert.That(l.Count, Is.EqualTo(0));
		Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0));
	}

	[Test]
	public void Load_MalformedFingerprint_NothingRegistered() {
		string good = Fp("extract-c");
		string json = "{\"schema\":\"" + NeuMatExExtractRegistryPersist.Schema + "\",\"fingerprints\":[\"" +
			good + "\",\"deadbeef\"]}";
		File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName), json);
		NeuMatExExtractRegistryPersistResult l = NeuMatExExtractRegistryPersist.Load(dir);
		Assert.That(l.Ok, Is.False);
		Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0), "fail-closed: no partial load");
	}

	[Test]
	public void Load_WrongSchema_Refused() {
		File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName),
			"{\"schema\":\"other\",\"fingerprints\":[]}");
		NeuMatExExtractRegistryPersistResult l = NeuMatExExtractRegistryPersist.Load(dir);
		Assert.That(l.Ok, Is.False);
		Assert.That(l.Error, Does.Contain("schema"));
	}

	[Test]
	public void Load_Garbage_Refused() {
		File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName), "not json {");
		NeuMatExExtractRegistryPersistResult l = NeuMatExExtractRegistryPersist.Load(dir);
		Assert.That(l.Ok, Is.False);
	}

	[Test]
	public void Loaded_UnlistedFingerprint_StaysRefused() {
		NeuMatExExtractRegistry.Register(Fp("extract-d"));
		Assert.That(NeuMatExExtractRegistryPersist.Save(dir).Ok, Is.True);
		NeuMatExExtractRegistry.ClearAll();
		Assert.That(NeuMatExExtractRegistryPersist.Load(dir).Ok, Is.True);
		Assert.That(NeuMatExExtractRegistry.IsRegistered(Fp("never-extracted")), Is.False,
			"TTO must still refuse fingerprints no extract registered");
	}

	[Test]
	public void Persist_DoesNotInventInferComplete() {
		// Persist only moves fingerprints; the LMRM extract still reports InferComplete=false.
		NeuMatExExtractRegistryPersist.Save(dir);
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.LockLayout(new NeuMatExLmrmJob {
			Kind = "extract",
			Profile = "mvp",
			DecoderLayout = NeuMatExDecoderLayout.MvpLmrm,
			ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive
		});
		Assert.That(r.InferComplete, Is.False);
	}
}
