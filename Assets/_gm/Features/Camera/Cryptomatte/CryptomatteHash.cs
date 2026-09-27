using System;
using System.Text;

namespace spz {

	/// <summary>
	/// Psyop Cryptomatte ids. Called by the CryptomatteSPZ add-on through
	/// spz.cmd.cryptomatte_id. MurmurHash3_32, seed 0, UTF-8, then the exponent
	/// nudge from HashingFunctions.mm3hash_float. Spec: docs/specs/spz-cryptomatte/spec.md
	/// </summary>
	public static class CryptomatteHash {

		public static uint Mm3HashFloatBits(string name) {
			if (name == "(null)") return 0u;
			uint hash = MurmurHash3_32(Encoding.UTF8.GetBytes(name ?? ""));
			uint exp = (hash >> 23) & 255u;
			if (exp == 0u || exp == 255u)
				hash ^= 1u << 23;
			return hash;
		}

		public static string IdToHex(uint bits) => bits.ToString("x8");

		/// <summary>
		/// List object IDs prints "name  hex". Preview Id must hash the name, not that whole line.
		/// </summary>
		public static string SanitizeObjectName(string objectName) {
			string s = (objectName ?? "").Trim().Trim('"');
			if (s.Length == 0) return s;
			int numbered = s.IndexOf(". ", StringComparison.Ordinal);
			if (numbered > 0) {
				bool digits = true;
				for (int i = 0; i < numbered; i++) {
					if (!char.IsDigit(s[i])) { digits = false; break; }
				}
				if (digits) s = s.Substring(numbered + 2).Trim();
			}
			int sp = s.LastIndexOf(' ');
			if (sp > 0) {
				string tok = s.Substring(sp + 1).Trim();
				if (IsHex8(tok))
					s = s.Substring(0, sp).Trim();
			}
			return s;
		}

		static bool IsHex8(string tok) {
			if (tok == null || tok.Length != 8) return false;
			for (int i = 0; i < 8; i++) {
				char c = tok[i];
				bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
				if (!hex) return false;
			}
			return true;
		}

		public static string LayerHash(string layerName) {
			string hex = IdToHex(Mm3HashFloatBits(layerName));
			return hex.Substring(0, 7);
		}

		public static float BitsToFloat(uint bits) {
			byte[] bytes = System.BitConverter.GetBytes(bits);
			return System.BitConverter.ToSingle(bytes, 0);
		}

		/// <summary>
		/// Single-camera exports hash the object name. Multi-view exports append
		/// the _viewCameras slot, which is not renumbered when a slot is inactive.
		/// A name that already ends in _camN is left as-is (Preview Id from List object IDs).
		/// </summary>
		public static bool TrySplitCameraSuffix(string objectName, out string baseName, out int? viewCameraIndex) {
			baseName = objectName ?? "";
			viewCameraIndex = null;
			if (string.IsNullOrEmpty(objectName)) return false;
			int at = objectName.LastIndexOf("_cam", System.StringComparison.Ordinal);
			if (at <= 0) return false;
			string rest = objectName.Substring(at + 4);
			if (rest.Length == 0 || !int.TryParse(rest, out int ix) || ix < 0) return false;
			baseName = objectName.Substring(0, at);
			if (string.IsNullOrEmpty(baseName)) return false;
			viewCameraIndex = ix;
			return true;
		}

		public static string ManifestKey(string objectName, int? viewCameraIndex) {
			if (string.IsNullOrEmpty(objectName))
				throw new System.ArgumentException("cryptomatte name is empty", nameof(objectName));
			if (TrySplitCameraSuffix(objectName, out string baseName, out int? existing)) {
				if (viewCameraIndex != null && viewCameraIndex.Value != existing.Value)
					throw new System.ArgumentException("camera_index does not match the name's _cam suffix");
				return baseName + "_cam" + existing.Value.ToString();
			}
			if (viewCameraIndex == null)
				return objectName;
			if (viewCameraIndex.Value < 0)
				throw new System.ArgumentOutOfRangeException(nameof(viewCameraIndex));
			return objectName + "_cam" + viewCameraIndex.Value.ToString();
		}

		public static uint MurmurHash3_32(byte[] data) {
			const uint c1 = 0xcc9e2d51u;
			const uint c2 = 0x1b873593u;
			int length = data.Length;
			uint h = 0u;
			int nblocks = length / 4;
			for (int i = 0; i < nblocks; i++) {
				int o = i * 4;
				uint k = (uint)(data[o] | (data[o + 1] << 8) | (data[o + 2] << 16) | (data[o + 3] << 24));
				k *= c1;
				k = (k << 15) | (k >> 17);
				k *= c2;
				h ^= k;
				h = (h << 13) | (h >> 19);
				h = h * 5u + 0xe6546b64u;
			}
			uint tail = 0u;
			int tailIndex = nblocks * 4;
			int remain = length & 3;
			if (remain >= 3) tail ^= (uint)data[tailIndex + 2] << 16;
			if (remain >= 2) tail ^= (uint)data[tailIndex + 1] << 8;
			if (remain >= 1) {
				tail ^= data[tailIndex];
				tail *= c1;
				tail = (tail << 15) | (tail >> 17);
				tail *= c2;
				h ^= tail;
			}
			h ^= (uint)length;
			h ^= h >> 16;
			h *= 0x85ebca6bu;
			h ^= h >> 13;
			h *= 0xc2b2ae35u;
			h ^= h >> 16;
			return h;
		}
	}
}
