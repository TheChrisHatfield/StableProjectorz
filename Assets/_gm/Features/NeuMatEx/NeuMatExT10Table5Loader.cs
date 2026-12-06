using System;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV cmp-53 (t10_table5 loader, host only): build a Table 5 three-net decoder from an explicit sidecar.
//
// The sidecar sits beside the last .spz as t10_table5_sidecar.json. It carries the weight arrays and the decoder_id
// they must hash to. The loader never invents weights and never uses an untrained stand-in as the decoder:
// the backend is built, LoadExported overwrites every layer from the sidecar, and only a matching DecoderId returns.
// Every failure is reported as "t10 loader not wired: ...". No training, no fetch, no Success or InferComplete.

namespace spz.NeuMatEx {

public sealed class NeuMatExT10LoadResult {
	public bool Ok;
	public string Error = string.Empty;
	public NeuMatExThreeNetBackend Decoder;
}

public static class NeuMatExT10Table5Loader {
	public const string Schema = "neumatex.t10_table5.v1";
	public const string SidecarFileName = "t10_table5_sidecar.json";
	// Same seed the job API already uses for Table 5 backends. LoadExported overwrites every weight it allocates.
	public const int Seed = 21;
	const string Refused = "t10 loader not wired: ";

	public static NeuMatExT10LoadResult TryLoadBeside(string spzPath) {
		// t9 loop 17: any parse or IO exception becomes a refusal, so the loader never throws past its Result.
		try {
			return TryLoadBesideCore(spzPath);
		} catch (Exception e) {
			return Fail("sidecar read failed (" + e.GetType().Name + "); fail closed");
		}
	}

	static NeuMatExT10LoadResult TryLoadBesideCore(string spzPath) {
		if (string.IsNullOrEmpty(spzPath)) return Fail("no project .spz (fail closed)");
		string folder = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(folder)) return Fail("no project folder (fail closed)");
		string path = Path.Combine(folder, SidecarFileName);
		if (!File.Exists(path)) return Fail("no " + SidecarFileName + " beside the .spz (fail closed)");

		JObject doc;
		try {
			doc = JObject.Parse(File.ReadAllText(path));
		} catch (Exception e) {
			return Fail("sidecar unreadable: " + e.Message);
		}
		if ((string)doc["schema"] != Schema) return Fail("sidecar schema must be " + Schema);
		if ((string)doc["layout"] != NeuMatExDecoderLayout.Table5TrmBasis)
			return Fail("sidecar layout must be " + NeuMatExDecoderLayout.Table5TrmBasis + " (R35/R207)");

		string decoderId = (string)doc["decoder_id"];
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(decoderId);
		} catch (ArgumentException e) {
			return Fail("sidecar decoder_id: " + e.Message);
		}

		if (!TryNet(doc["eval"], "eval", out double[][] evalW, out double[][] evalB, out string err)) return Fail(err);
		if (!TryNet(doc["sample"], "sample", out double[][] sampleW, out double[][] sampleB, out err)) return Fail(err);
		if (!TryNet(doc["albedo"], "albedo", out double[][] albedoW, out double[][] albedoB, out err)) return Fail(err);

		var net = new NeuMatExThreeNetBackend(Seed, NeuMatExThreeNetLayout.Table5TrmBasis);
		try {
			net.LoadExported(evalW, evalB, sampleW, sampleB, albedoW, albedoB);
		} catch (Exception e) {
			return Fail("sidecar weights rejected: " + e.Message);
		}
		if (!string.Equals(net.DecoderId, decoderId, StringComparison.Ordinal))
			return Fail("sidecar decoder_id does not match the loaded weights (mismatch; fail closed)");
		return new NeuMatExT10LoadResult { Ok = true, Decoder = net };
	}

	static bool TryNet(JToken node, string name, out double[][] w, out double[][] b, out string error) {
		w = null;
		b = null;
		error = string.Empty;
		JToken wTok = node?["w"];
		JToken bTok = node?["b"];
		if (!(wTok is JArray) || !(bTok is JArray)) {
			error = Refused + "sidecar " + name + " needs w and b arrays (fail closed)";
			return false;
		}
		try {
			w = wTok.ToObject<double[][]>();
			b = bTok.ToObject<double[][]>();
		} catch (Exception e) {
			error = Refused + "sidecar " + name + " arrays unreadable: " + e.Message;
			return false;
		}
		if (w == null || b == null) {
			error = Refused + "sidecar " + name + " arrays are null (fail closed)";
			return false;
		}
		return true;
	}

	static NeuMatExT10LoadResult Fail(string why) =>
		new NeuMatExT10LoadResult { Ok = false, Error = Refused + why };
}
}
