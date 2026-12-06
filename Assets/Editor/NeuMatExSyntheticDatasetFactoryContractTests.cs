using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T4 factory (R29, R117, R180–R190, R202). Independent Test names the factory, not a PNG dump.
public sealed class NeuMatExSyntheticDatasetFactoryContractTests {

	[Test]
	public void Factory_EmitsOneRowPerType_OnNamedKnownScene() {
		NeuMatExDatasetManifest m = NeuMatExSyntheticDatasetFactory.Build(7);
		Assert.That(m.Rows.Count, Is.EqualTo(6));
		Assert.That(m.Geometry, Is.EqualTo("unit_sphere"));
		Assert.That(m.Cameras, Is.EquivalentTo(new[] { "cam_front", "cam_oblique" }));
		Assert.That(m.Lights, Is.EquivalentTo(new[] { "dir_key", "dir_fill" }));
		Assert.That(m.LightingProbeId, Is.EqualTo("synthetic_known_light_v0"));
		for (int t = 0; t < 6; t++) {
			Assert.That(m.Rows[t].EnhancementType, Is.EqualTo(t));
			Assert.That(m.Rows[t].Package, Is.Not.Null);
			Assert.That(m.Rows[t].Provenance["enhancement_type"].Value<int>(), Is.EqualTo(t));
			Assert.That(m.Rows[t].Provenance["lighting_probe_id"].Value<string>(), Is.EqualTo(m.LightingProbeId));
			Assert.That(m.Rows[t].Provenance["decoder_id"].Value<string>(), Does.StartWith("sha256:"));
		}
	}

	[Test]
	public void Factory_YuAbsent_IsOwnBasis_DoesNotClaimPaperDecoder() {
		// T4: own-basis when Yu weights are absent (R117); hash_scope matches decoder_layout before hashing.
		Assert.That(NeuMatExSyntheticDatasetFactory.YuWeightsPresent(null), Is.False);
		Assert.That(NeuMatExSyntheticDatasetFactory.YuWeightsPresent(""), Is.False);
		string emptyDir = Path.Combine(Path.GetTempPath(), "neumatex-t4-no-yu-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(emptyDir);
		try {
			Assert.That(NeuMatExSyntheticDatasetFactory.YuWeightsPresent(emptyDir), Is.False);
			NeuMatExDatasetManifest m = NeuMatExSyntheticDatasetFactory.Build(11, yuSearchDirectory: emptyDir);
			Assert.That(m.YuWeightsPresent, Is.False);
			Assert.That(m.ClaimsPaperDecoder, Is.False);
			Assert.That(m.DecoderLayout, Is.EqualTo(NeuMatExDecoderLayout.MvpEvalOnly));
			string json = NeuMatExSyntheticDatasetFactory.SerializeManifest(m);
			Assert.That(json, Does.Not.Contain("paper decoder\""));
			Assert.That(json.ToLowerInvariant(), Does.Contain("not a paper decoder"));
			Assert.That((bool)JObject.Parse(json)["claims_paper_decoder"], Is.False);
		} finally {
			Directory.Delete(emptyDir, true);
		}
	}

	[Test]
	public void Factory_MismatchedHashScope_FailsBeforeHashing() {
		var ex = Assert.Throws<ArgumentException>(() =>
			NeuMatExSyntheticDatasetFactory.Build(3,
				decoderLayout: NeuMatExDecoderLayout.MvpEvalOnly,
				hashScope: NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(ex.Message, Does.Contain("hash_scope"));
	}

	[Test]
	public void Factory_UnnamedDecoderLayout_FailsBeforeHashing() {
		Assert.Throws<ArgumentException>(() =>
			NeuMatExDecoderLayout.RequireLayoutMatchesScope("", NeuMatExDecoderGuard.HashScopeEvalOnly));
	}

	[Test]
	public void Factory_Provenance_RecordsR29AndR202Labels() {
		// T4: masks=procedural_or_constant, metal_pool=random_color_only, license, decoder_layout before hash.
		NeuMatExDatasetManifest m = NeuMatExSyntheticDatasetFactory.Build(19);
		Assert.That(m.License, Is.EqualTo("unknown_synthetic_own_basis"));
		foreach (NeuMatExDatasetRow row in m.Rows) {
			JObject p = row.Provenance;
			Assert.That(p["source_dataset"].Value<string>(), Is.EqualTo(NeuMatExSyntheticDatasetFactory.DatasetName));
			Assert.That(p["license"].Value<string>(), Is.EqualTo("unknown_synthetic_own_basis"));
			// Loop 32 (b9): an unknown license must not be flagged as resolved.
			Assert.That(p["license_unresolved"].Value<bool>(), Is.True);
			Assert.That(p["split"].Value<string>(), Is.EqualTo("train"));
			Assert.That(p["masks"].Value<string>(), Is.EqualTo("procedural_or_constant"));
			Assert.That(p["metal_pool"].Value<string>(), Is.EqualTo("random_color_only"));
			Assert.That(p["decoder_layout"].Value<string>(), Is.EqualTo(NeuMatExDecoderLayout.MvpEvalOnly));
			Assert.That(p["hash_scope"].Value<string>(), Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
			Assert.That(NeuMatExDecoderLayout.HashScopeFor(p["decoder_layout"].Value<string>()),
				Is.EqualTo(p["hash_scope"].Value<string>()));
		}
	}

	[Test]
	public void Factory_Types4And5_StayDielectricOnly() {
		NeuMatExDatasetManifest m = NeuMatExSyntheticDatasetFactory.Build(23);
		foreach (int t in new[] { 4, 5 }) {
			var mat = new NeuMatExAnalyticalMaterial(t, m.Rows[t].Package.Analytical);
			Assert.That(mat.DielectricLocked, Is.True, "type " + t);
			Assert.That(mat.EffectiveMetalness, Is.EqualTo(0.0));
		}
	}

	[Test]
	public void Factory_Independence_NoWanImportInSource() {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", "NeuMatEx", "NeuMatExSyntheticDatasetFactory.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Not.Contain("UnityEngine"));
		Assert.That(src, Does.Contain("own-basis"));
	}
}
