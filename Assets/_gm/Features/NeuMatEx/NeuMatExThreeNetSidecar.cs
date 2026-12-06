using System;
using System.Globalization;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV portable three-net weight sidecar (R205 / R15).
//
// slice.v0 JSON has no eval/sample/albedo bytes. This schema is a NEW document
// (MUST NOT load as neumatex.material.slice.v0). decoder_layout is named before hash
// (a4_extract ↔ a4_three_net, table5_trm_basis ↔ table5_three_net). Missing or unknown
// layouts fail closed. Not a training pass.

namespace spz.NeuMatEx {

public sealed class NeuMatExThreeNetSidecarResult {
	public bool Ok;
	public string Error = string.Empty;
	public NeuMatExThreeNetBackend Decoder;
	public string LayoutName;
	public string HashScope;
	public string DecoderId;
	public string Schema;
}

public static class NeuMatExThreeNetSidecar {
	public const string SchemaId = "neumatex.weights.three_net.v0";
	public const string EvalDtype = "ieee754_binary64_le";
	public const string HashOrder = "arch_tag,eval,sample,albedo";

	public static string Write(NeuMatExThreeNetBackend net) {
		if (net == null) throw new ArgumentNullException(nameof(net));
		if (string.IsNullOrWhiteSpace(net.LayoutName))
			throw new ArgumentException("decoder_layout must be named before hashing (R202/R205).");
		NeuMatExDecoderLayout.RequireLayoutMatchesScope(net.LayoutName, net.HashScope);
		net.CopyEvalWeights(out double[][] evalW, out double[][] evalB);
		net.CopySampleWeights(out double[][] sampleW, out double[][] sampleB);
		net.CopyAlbedoWeights(out double[][] albedoW, out double[][] albedoB);
		var json = new JObject {
			["schema"] = SchemaId,
			["decoder_layout"] = net.LayoutName,
			["hash_scope"] = net.HashScope,
			["arch_tag"] = net.ArchTag,
			["eval_dtype"] = EvalDtype,
			["hash_order"] = HashOrder,
			["decoder_id"] = net.DecoderId,
			["eval"] = NetObject(evalW, evalB),
			["sample"] = NetObject(sampleW, sampleB),
			["albedo"] = NetObject(albedoW, albedoB)
		};
		return json.ToString(Newtonsoft.Json.Formatting.Indented);
	}

	public static NeuMatExThreeNetSidecarResult Load(string json, string expectedLayout = null) {
		if (string.IsNullOrWhiteSpace(json))
			return Fail("MUST resolve three-net sidecar before Path A / T4c (R205). Missing sidecar.");
		JObject j;
		try {
			j = JObject.Parse(json);
		} catch (Exception e) {
			return Fail("three-net sidecar JSON is corrupt (R205): " + e.Message);
		}

		// Loop 36 (b9): explicit (string) casts threw InvalidCastException out of this fail-result API when a field held an
		// object or array. TextOf reads every field as text, so a wrong type becomes an ordinary refusal.
		string schema = TextOf(j["schema"]).Trim();
		if (string.Equals(schema, NeuMatExMaterialPackage.SchemaId, StringComparison.Ordinal))
			return Fail("MUST NOT load slice.v0 as a three-net sidecar (R205). No eval bytes on slice.v0.");
		if (schema != SchemaId)
			return Fail("Unknown sidecar schema '" + schema + "'. Expected " + SchemaId + " (R205).");

		string layout = TextOf(j["decoder_layout"]).Trim();
		if (string.IsNullOrEmpty(layout))
			return Fail("decoder_layout must be named before hashing (R202/R205). Missing layout.");
		if (layout != NeuMatExThreeNetBackend.DecoderLayout &&
		    layout != NeuMatExThreeNetBackend.DecoderLayoutTable5)
			return Fail("Unknown decoder_layout '" + layout +
			            "'. Allowed a4_extract | table5_trm_basis (R202/R205).");
		if (!string.IsNullOrEmpty(expectedLayout) &&
		    !string.Equals(layout, expectedLayout, StringComparison.Ordinal))
			return Fail("sidecar decoder_layout '" + layout + "' does not match required '" +
			            expectedLayout + "' (R205). MUST NOT mix A.4 and Table 5.");

		string scope = TextOf(j["hash_scope"]).Trim();
		try {
			NeuMatExDecoderLayout.RequireLayoutMatchesScope(layout, scope);
		} catch (Exception e) {
			return Fail(e.Message);
		}

		string dtype = TextOf(j["eval_dtype"]).Trim();
		if (!string.IsNullOrEmpty(dtype) && dtype != EvalDtype)
			return Fail("eval_dtype must be " + EvalDtype + " (R205). got=" + dtype);

		if (j["eval"] == null || j["sample"] == null || j["albedo"] == null)
			return Fail("three-net sidecar is partial: eval, sample, and albedo are required (R205).");

		NeuMatExThreeNetLayout enumLayout = layout == NeuMatExThreeNetBackend.DecoderLayoutTable5
			? NeuMatExThreeNetLayout.Table5TrmBasis
			: NeuMatExThreeNetLayout.A4Extract;
		var net = new NeuMatExThreeNetBackend(0, enumLayout);
		try {
			ReadNet(j["eval"], out double[][] evalW, out double[][] evalB, "eval");
			ReadNet(j["sample"], out double[][] sampleW, out double[][] sampleB, "sample");
			ReadNet(j["albedo"], out double[][] albedoW, out double[][] albedoB, "albedo");
			net.LoadExported(evalW, evalB, sampleW, sampleB, albedoW, albedoB);
		} catch (Exception e) {
			return Fail(e.Message);
		}

		string claimedId = TextOf(j["decoder_id"]).Trim();
		if (!string.IsNullOrEmpty(claimedId)) {
			try {
				NeuMatExDecoderGuard.RequireSha256ContentId(claimedId);
				NeuMatExDecoderGuard.RequireSameId(net.DecoderId, claimedId, "sidecar decoder_id vs hashed nets (R51/R205)");
			} catch (Exception e) {
				return Fail(e.Message);
			}
		}

		return new NeuMatExThreeNetSidecarResult {
			Ok = true,
			Decoder = net,
			LayoutName = net.LayoutName,
			HashScope = net.HashScope,
			DecoderId = net.DecoderId,
			Schema = SchemaId
		};
	}

	// Non-text values (object, array, null) read as empty, so the caller's existing missing or unknown checks refuse them.
	static string TextOf(JToken t) {
		var v = t as JValue;
		if (v == null || v.Value == null) return string.Empty;
		return Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? string.Empty;
	}

	static JObject NetObject(double[][] w, double[][] b) {
		var layers = new JArray();
		for (int l = 0; l < w.Length; l++) {
			layers.Add(new JObject {
				["w"] = Doubles(w[l]),
				["b"] = Doubles(b[l])
			});
		}
		return new JObject { ["layers"] = layers };
	}

	static JArray Doubles(double[] v) {
		var a = new JArray();
		for (int i = 0; i < v.Length; i++) a.Add(v[i]);
		return a;
	}

	static void ReadNet(JToken token, out double[][] w, out double[][] b, string net) {
		w = null;
		b = null;
		var obj = token as JObject;
		if (obj == null) throw new ArgumentException(net + " sidecar must be an object (R205).");
		var layers = obj["layers"] as JArray;
		if (layers == null || layers.Count == 0)
			throw new ArgumentException(net + " sidecar layers missing (R205).");
		w = new double[layers.Count][];
		b = new double[layers.Count][];
		for (int l = 0; l < layers.Count; l++) {
			var layer = layers[l] as JObject;
			if (layer == null) throw new ArgumentException(net + " sidecar layer '" + l + "' is corrupt (R205).");
			w[l] = ReadDoubles(layer["w"], net + ".w[" + l + "]");
			b[l] = ReadDoubles(layer["b"], net + ".b[" + l + "]");
		}
	}

	static double[] ReadDoubles(JToken t, string name) {
		var arr = t as JArray;
		if (arr == null || arr.Count == 0)
			throw new ArgumentException(name + " is missing or empty (R205).");
		var v = new double[arr.Count];
		for (int i = 0; i < arr.Count; i++) {
			if (arr[i] == null ||
			    (arr[i].Type != JTokenType.Float && arr[i].Type != JTokenType.Integer))
				throw new ArgumentException(name + " is partial or corrupt (R205).");
			v[i] = (double)arr[i];
		}
		NeuMatExEvalDecoder.RequireFinite(v, name);
		return v;
	}

	static NeuMatExThreeNetSidecarResult Fail(string error) =>
		new NeuMatExThreeNetSidecarResult { Ok = false, Error = error };
}

}
