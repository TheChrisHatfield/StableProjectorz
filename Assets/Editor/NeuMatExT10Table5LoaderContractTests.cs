using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53 (t10_table5 loader): fail-closed sidecar. A decoder is returned only when the explicit weights
// load and their DecoderId matches the sidecar. Round-trip fixture below is a copy of a real table5 backend's weights
// (test mechanics only). It is not a trained T10 decoder, and nothing here claims Success or InferComplete.
public sealed class NeuMatExT10Table5LoaderContractTests {

	string root;
	string spz;

	[SetUp]
	public void Setup() {
		root = Path.Combine(Path.GetTempPath(), "neumatex-t10load-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
	}

	[TearDown]
	public void Teardown() {
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	static JObject SidecarFrom(NeuMatExThreeNetBackend net) {
		net.CopyEvalWeights(out double[][] ew, out double[][] eb);
		net.CopySampleWeights(out double[][] sw, out double[][] sb);
		net.CopyAlbedoWeights(out double[][] aw, out double[][] ab);
		return new JObject {
			["schema"] = NeuMatExT10Table5Loader.Schema,
			["layout"] = NeuMatExDecoderLayout.Table5TrmBasis,
			["decoder_id"] = net.DecoderId,
			["eval"] = new JObject { ["w"] = JArray.FromObject(ew), ["b"] = JArray.FromObject(eb) },
			["sample"] = new JObject { ["w"] = JArray.FromObject(sw), ["b"] = JArray.FromObject(sb) },
			["albedo"] = new JObject { ["w"] = JArray.FromObject(aw), ["b"] = JArray.FromObject(ab) }
		};
	}

	void WriteSidecar(JObject doc) =>
		File.WriteAllText(Path.Combine(root, NeuMatExT10Table5Loader.SidecarFileName), doc.ToString());

	[Test]
	public void NoSpz_IsRefusedAsLoaderNotWired() {
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(null);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.StartWith("t10 loader not wired:"));
	}

	[Test]
	public void NoSidecarBesideSpz_IsRefused() {
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(spz);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.StartWith("t10 loader not wired:"));
		Assert.That(r.Error, Does.Contain("no t10_table5_sidecar.json"));
		Assert.That(r.Decoder, Is.Null);
	}

	[Test]
	public void RoundTrip_ExplicitWeights_LoadsAndMatchesDecoderId() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		WriteSidecar(SidecarFrom(source));
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(spz);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Decoder, Is.Not.Null);
		Assert.That(r.Decoder.DecoderId, Is.EqualTo(source.DecoderId));
	}

	[Test]
	public void DecoderIdMismatch_IsRefused() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		JObject doc = SidecarFrom(source);
		doc["decoder_id"] = "sha256:" + new string('c', 64);
		WriteSidecar(doc);
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(spz);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("does not match"));
		Assert.That(r.Decoder, Is.Null, "no decoder returned on mismatch");
	}

	[Test]
	public void TruncatedSampleLayers_AreRejectedByLoadExported() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		JObject doc = SidecarFrom(source);
		JArray sw = (JArray)doc["sample"]["w"];
		sw.RemoveAt(sw.Count - 1);
		WriteSidecar(doc);
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(spz);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.StartWith("t10 loader not wired:"));
		Assert.That(r.Decoder, Is.Null);
	}

	[Test]
	public void WrongSchemaOrLayout_IsRefused() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		JObject schema = SidecarFrom(source);
		schema["schema"] = "other";
		WriteSidecar(schema);
		Assert.That(NeuMatExT10Table5Loader.TryLoadBeside(spz).Ok, Is.False);

		JObject layout = SidecarFrom(source);
		layout["layout"] = NeuMatExDecoderLayout.A4Extract;
		WriteSidecar(layout);
		NeuMatExT10LoadResult r = NeuMatExT10Table5Loader.TryLoadBeside(spz);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("table5_trm_basis"));
	}

	[Test]
	public void MissingArraysOrBadDecoderId_AreRefused() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		JObject noEval = SidecarFrom(source);
		noEval.Remove("eval");
		WriteSidecar(noEval);
		Assert.That(NeuMatExT10Table5Loader.TryLoadBeside(spz).Error, Does.Contain("needs w and b"));

		JObject badId = SidecarFrom(source);
		badId["decoder_id"] = "abc";
		WriteSidecar(badId);
		Assert.That(NeuMatExT10Table5Loader.TryLoadBeside(spz).Ok, Is.False);
	}

	[Test]
	public void Source_Loader_NoStandIn_NoInferenceOrSuccess_NoRemote() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExT10Table5Loader.cs"));
		Assert.That(src, Does.Not.Contain("CreateTable5"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
		Assert.That(src, Does.Not.Contain("huggingface"));
	}

	[Test]
	public void GenerateGate_WithVerifiedSidecar_PassesThisGate_NotCosmos() {
		var source = new NeuMatExThreeNetBackend(NeuMatExT10Table5Loader.Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		WriteSidecar(SidecarFrom(source));
		byte[] payload = Encoding.ASCII.GetBytes("t10-weights-entry");
		File.WriteAllBytes(Path.Combine(root, "t10.bin"), payload);
		var doc = new JObject {
			["schema"] = NeuMatExCheckpointProbe.Schema,
			["entries"] = new JArray { new JObject {
				["name"] = "t10.bin",
				["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(payload),
				["slot"] = NeuMatExCheckpointProbe.SlotT10Table5,
				["family"] = NeuMatExCheckpointProbe.FamilyTable5
			} }
		};
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName), doc.ToString());
		Assert.That(NeuMatExCheckpointProbe.TryConsultForGenerate(spz, out string err), Is.True, err);
	}

	// t9 loop 17: a sidecar whose schema is a JSON object used to throw InvalidCastException out of the loader.
	// The loader must refuse with a "t10 loader not wired" Error instead.
	[Test]
	public void Q_Loop17_NonStringSchema_RefusesInsteadOfThrowing() {
		WriteSidecar(new JObject { ["schema"] = new JObject { ["x"] = 1 } });
		NeuMatExT10LoadResult r = null;
		Assert.DoesNotThrow(() => r = NeuMatExT10Table5Loader.TryLoadBeside(spz));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.StartWith("t10 loader not wired:"));
	}

	[Test]
	public void GenerateGate_WithManifestButNoSidecar_RefusesAsLoaderNotWired() {
		byte[] payload = Encoding.ASCII.GetBytes("t10-weights-entry-2");
		File.WriteAllBytes(Path.Combine(root, "t10.bin"), payload);
		var doc = new JObject {
			["schema"] = NeuMatExCheckpointProbe.Schema,
			["entries"] = new JArray { new JObject {
				["name"] = "t10.bin",
				["fingerprint"] = NeuMatExExtractRegistry.Fingerprint(payload),
				["slot"] = NeuMatExCheckpointProbe.SlotT10Table5,
				["family"] = NeuMatExCheckpointProbe.FamilyTable5
			} }
		};
		File.WriteAllText(Path.Combine(root, NeuMatExCheckpointProbe.ManifestFileName), doc.ToString());
		Assert.That(NeuMatExCheckpointProbe.TryConsultForGenerate(spz, out string err), Is.False);
		Assert.That(err, Does.Contain("t10 loader not wired"));
	}
}
