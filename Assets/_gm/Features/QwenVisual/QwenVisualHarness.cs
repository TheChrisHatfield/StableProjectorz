using System.IO;

// QWEN_VISUAL_MODEL T1 — in-app harness bind of the local Instruct snapshot (spec R2, R4, R26).
//
// Cartridge mine (still spec, not GGUF runtime):
//  - Official GGUF/mtmd path is two-file (LLM + mmproj) — T2+. T1 does not load weights or call llama.cpp.
//  - R4 fail-closed local directory; MUST NOT silent Hub download.
//  - One id Qwen3-VL-30B-A3B-Instruct. config architecture strings are NOT a bind MUST (MoE guard).

namespace spz.QwenVisual {

	public sealed class QwenVisualBind {
		public bool Ok;
		public string Error;
		public string Path;
		public string ModelId;
		public bool WeightsLoaded;
		public bool HubDownloadAttempted;
		public int SafetensorShards;
	}

	public static class QwenVisualHarness {
		public const string InstructId = "Qwen3-VL-30B-A3B-Instruct";
		public const string DefaultLocalSnapshot =
			@"F:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/models/Qwen/Qwen3-VL-30B-A3B-Instruct";

		/// <summary>
		/// Bind the local HF snapshot. Does not load tensors and does not download.
		/// </summary>
		public static QwenVisualBind BindLocal(string path = null) {
			if (string.IsNullOrWhiteSpace(path))
				path = DefaultLocalSnapshot;

			var bind = new QwenVisualBind {
				Path = path,
				ModelId = InstructId,
				WeightsLoaded = false,
				HubDownloadAttempted = false,
			};

			if (!Directory.Exists(path)) {
				bind.Error = "local snapshot missing (fail closed; no Hub download)";
				return bind;
			}

			if (!File.Exists(Path.Combine(path, "config.json"))) {
				bind.Error = "config.json missing (fail closed; no Hub download)";
				return bind;
			}

			string[] shards = Directory.GetFiles(path, "model-*-of-*.safetensors");
			if (shards == null || shards.Length == 0) {
				bind.Error = "no safetensor shards (fail closed; no Hub download)";
				return bind;
			}

			bind.SafetensorShards = shards.Length;
			bind.Ok = true;
			return bind;
		}
	}
}
