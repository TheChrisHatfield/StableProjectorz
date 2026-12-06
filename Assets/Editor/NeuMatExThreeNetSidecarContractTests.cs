using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV R205 portable three-net sidecar. Not a train pass. Not slice.v0.
public sealed class NeuMatExThreeNetSidecarContractTests {

	[Test]
	public void WriteLoad_A4_RoundTripSameDecoderId() {
		var net = new NeuMatExThreeNetBackend(21);
		string json = NeuMatExThreeNetSidecar.Write(net);
		JObject j = JObject.Parse(json);
		Assert.That((string)j["schema"], Is.EqualTo(NeuMatExThreeNetSidecar.SchemaId));
		Assert.That((string)j["decoder_layout"], Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayout));
		Assert.That((string)j["hash_scope"], Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(j["eval"], Is.Not.Null);
		Assert.That(j["sample"], Is.Not.Null);
		Assert.That(j["albedo"], Is.Not.Null);
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(json);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.DecoderId, Is.EqualTo(net.DecoderId));
		Assert.That(r.Decoder.AlbedoOutputDim, Is.EqualTo(3));
	}

	[Test]
	public void WriteLoad_Table5_RoundTrip_DoesNotMixA4() {
		var net = NeuMatExThreeNetBackend.CreateTable5(21);
		string json = NeuMatExThreeNetSidecar.Write(net);
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(json);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayoutTable5));
		Assert.That(r.Decoder.AlbedoOutputDim, Is.EqualTo(4));
		NeuMatExThreeNetSidecarResult mix = NeuMatExThreeNetSidecar.Load(
			json, NeuMatExThreeNetBackend.DecoderLayout);
		Assert.That(mix.Ok, Is.False);
		Assert.That(mix.Error, Does.Contain("mix"));
	}

	[Test]
	public void Load_MissingSidecar_FailsClosed() {
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(null);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Decoder, Is.Null);
		Assert.That(r.Error, Does.Contain("Missing sidecar"));
		r = NeuMatExThreeNetSidecar.Load("   ");
		Assert.That(r.Ok, Is.False);
	}

	[Test]
	public void Load_SliceV0_FailsClosed() {
		string slice = "{\"schema\":\"" + NeuMatExMaterialPackage.SchemaId +
		               "\",\"decoder_layout\":\"a4_extract\"}";
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(slice);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("slice.v0"));
	}

	[Test]
	public void Q_Loop36_Load_NonTextFields_FailClosed_NoThrow() {
			// Loop 36 (b9): a schema, layout, or scope holding an object or array must return a refusal, not throw.
			string[] bodies = {
				"{\"schema\":{}}",
				"{\"schema\":\"" + NeuMatExThreeNetSidecar.SchemaId + "\",\"decoder_layout\":[1]}",
				"{\"schema\":\"" + NeuMatExThreeNetSidecar.SchemaId + "\",\"decoder_layout\":\"a4_extract\",\"hash_scope\":{}}"
			};
			foreach (string body in bodies) {
				NeuMatExThreeNetSidecarResult r = null;
				Assert.DoesNotThrow(() => r = NeuMatExThreeNetSidecar.Load(body), body);
				Assert.That(r.Ok, Is.False, body);
			}
		}

		[Test]
		public void Load_UnknownLayout_FailsClosed() {
		string json = NeuMatExThreeNetSidecar.Write(new NeuMatExThreeNetBackend(7));
		JObject j = JObject.Parse(json);
		j["decoder_layout"] = "mvp_eval_only";
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(j.ToString());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Unknown decoder_layout"));
	}

	[Test]
	public void Load_MissingLayout_FailsClosed() {
		string json = NeuMatExThreeNetSidecar.Write(new NeuMatExThreeNetBackend(7));
		JObject j = JObject.Parse(json);
		j.Remove("decoder_layout");
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(j.ToString());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Missing layout"));
	}

	[Test]
	public void Load_PartialMissingAlbedo_FailsClosed() {
		string json = NeuMatExThreeNetSidecar.Write(new NeuMatExThreeNetBackend(7));
		JObject j = JObject.Parse(json);
		j.Remove("albedo");
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(j.ToString());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("partial"));
	}

	[Test]
	public void Load_CorruptLayerLength_FailsClosed() {
		string json = NeuMatExThreeNetSidecar.Write(new NeuMatExThreeNetBackend(7));
		JObject j = JObject.Parse(json);
		((JObject)((JArray)j["eval"]["layers"])[0])["w"] = new JArray(1.0);
		NeuMatExThreeNetSidecarResult r = NeuMatExThreeNetSidecar.Load(j.ToString());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("corrupt").Or.Contain("mismatch"));
	}

	[Test]
	public void PathA_BakeFromSidecar_A4() {
		var net = new NeuMatExThreeNetBackend(21);
		string json = NeuMatExThreeNetSidecar.Write(net);
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeFromSidecar(
			NeuMatExRelightHarness.CreateSyntheticRequest(), json);
		Assert.That(r.Ok, Is.True, r.Error);
		NeuMatExPathABaker.RequirePathA(r.Package);
		Assert.That(r.Package.DecoderId, Is.EqualTo(net.DecoderId));
	}

	[Test]
	public void PathA_BakeFromSidecar_Missing_Fails() {
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeFromSidecar(
			NeuMatExRelightHarness.CreateSyntheticRequest(), null);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Missing sidecar"));
	}

	[Test]
	public void PathA_BakeA4FromSidecar_Table5_Fails() {
		string json = NeuMatExThreeNetSidecar.Write(NeuMatExThreeNetBackend.CreateTable5(21));
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeA4FromSidecar(
			NeuMatExRelightHarness.CreateSyntheticRequest(), json);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4_extract").Or.Contain("mix").Or.Contain("A.4"));
	}

	[Test]
	public void T4c_RequireSidecar_Missing_Fails_DoesNotTrain() {
		var job = new NeuMatExExtractThreeNetJob {
			Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain,
			Profile = "mvp",
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			Corpus = NeuMatExExtractThreeNetTrain.CorpusT4Factory,
			Seed = 21,
			RequireSidecar = true
		};
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.TrainComplete, Is.False);
		Assert.That(r.Error, Does.Contain("sidecar"));
	}

	[Test]
	// Loop 10 (b9): the live chain must NOT report a bake success built from the synthetic slice material.
	// The sidecar populates; the bake itself refuses (no artist request is wired). No train loop either way.
	public void LiveChain_PopulateSidecar_ThenBakePathALive_RefusesSyntheticBake() {
		var job = new NeuMatExExtractThreeNetJob {
			Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain,
			Profile = "mvp",
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			Corpus = NeuMatExExtractThreeNetTrain.CorpusT4Factory,
			Seed = 21
		};
		NeuMatExExtractThreeNetResult pop = NeuMatExExtractThreeNetTrain.PopulateSidecar(job);
		Assert.That(pop.Ok, Is.True, pop.Error);
		Assert.That(pop.TrainComplete, Is.False);
		Assert.That(pop.SidecarJson, Is.Not.Null.And.Not.Empty);
		NeuMatExCompileResult bake = NeuMatExExtractThreeNetTrain.BakePathALive(pop);
		Assert.That(bake.Ok, Is.False, "synthetic slice material must not produce a bake success");
		Assert.That(bake.Package, Is.Null);
		Assert.That(bake.Error, Does.Contain("not wired to the artist material"));
	}

	[Test]
	public void Q_Loop10_ExtractTrain_DoesNotBakeSyntheticRequest() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExExtractThreeNetTrain.cs"));
		Assert.That(src, Does.Not.Contain("CreateSyntheticRequest"));
		Assert.That(src, Does.Contain("RefuseSyntheticBake()"));
	}

	[Test]
	public void LiveChain_BakePathALive_MissingSidecar_Fails() {
		var empty = new NeuMatExExtractThreeNetResult { Ok = true, SidecarJson = "" };
		NeuMatExCompileResult r = NeuMatExExtractThreeNetTrain.BakePathALive(empty);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Missing sidecar"));
	}

	[Test]
	public void T4c_Run_WritesSidecar_ThenPathAResolves() {
		var job = new NeuMatExExtractThreeNetJob {
			Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain,
			Profile = "mvp",
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			Corpus = NeuMatExExtractThreeNetTrain.CorpusT4Factory,
			Seed = 21
		};
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.SidecarJson, Is.Not.Null.And.Not.Empty);
		NeuMatExThreeNetSidecarResult load = NeuMatExThreeNetSidecar.Load(
			r.SidecarJson, NeuMatExThreeNetBackend.DecoderLayout);
		Assert.That(load.Ok, Is.True, load.Error);
		Assert.That(load.DecoderId, Is.EqualTo(r.Decoder.DecoderId));
		NeuMatExCompileResult bake = NeuMatExPathABaker.BakeA4FromSidecar(
			NeuMatExRelightHarness.CreateSyntheticRequest(), r.SidecarJson);
		Assert.That(bake.Ok, Is.True, bake.Error);
	}
}
