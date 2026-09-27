using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace spz {

	/// <summary>
	/// One-part OpenEXR, ZIP scanline blocks, float channels, cryptomatte header.
	/// Scanline 0 is the top of the image. Spec: docs/specs/spz-cryptomatte/spec.md
	/// </summary>
	public static class CryptomatteExrWriter {

		public static readonly string[] ObjectChannels = {
			"ViewLayer.CryptoObject00.r",
			"ViewLayer.CryptoObject00.g",
			"ViewLayer.CryptoObject00.b",
			"ViewLayer.CryptoObject00.a",
			"ViewLayer.CryptoObject01.r",
			"ViewLayer.CryptoObject01.g",
			"ViewLayer.CryptoObject01.b",
			"ViewLayer.CryptoObject01.a",
			"ViewLayer.CryptoObject02.r",
			"ViewLayer.CryptoObject02.g",
			"ViewLayer.CryptoObject02.b",
			"ViewLayer.CryptoObject02.a",
		};

		public static void WriteObjectMatte(string path, int width, int height, float[] idBottomUp, float[] coverageBottomUp, IList<string> manifestKeys, float[] materialBottomUp = null, float[] assetBottomUp = null, IList<string> materialKeys = null, IList<string> assetKeys = null) {
			if (width <= 0 || height <= 0) throw new ArgumentException("EXR size is empty");
			if (idBottomUp == null || idBottomUp.Length != width * height) throw new ArgumentException("id buffer size");
			if (coverageBottomUp == null || coverageBottomUp.Length != width * height) throw new ArgumentException("coverage buffer size");
			if (manifestKeys == null || manifestKeys.Count == 0)
				throw new ArgumentException("object manifest is empty");
			bool anyCoverage = false;
			for (int i = 0; i < coverageBottomUp.Length; i++) {
				if (coverageBottomUp[i] > 0f) { anyCoverage = true; break; }
			}
			if (!anyCoverage)
				throw new ArgumentException("coverage channel is empty");
			if (materialBottomUp != null && materialBottomUp.Length != width * height)
				throw new ArgumentException("material buffer size");
			if (assetBottomUp != null && assetBottomUp.Length != width * height)
				throw new ArgumentException("asset buffer size");

			var channels = new List<string>(ObjectChannels);
			AddZeroRankSet(channels, "ViewLayer.CryptoMaterial");
			AddZeroRankSet(channels, "ViewLayer.CryptoAsset");
			channels.Sort(StringComparer.Ordinal);

			using (var header = new MemoryStream())
			using (var w = new BinaryWriter(header)) {
				WriteChlist(w, channels);
				byte[] headerBytes = header.ToArray();
				using (var file = new FileStream(path, FileMode.Create, FileAccess.Write))
				using (var bw = new BinaryWriter(file)) {
					bw.Write(20000630);
					bw.Write(2);
					WriteAttr(bw, "channels", "chlist", headerBytes);
					WriteAttr(bw, "compression", "compression", new byte[] { 3 });
					WriteBox(bw, "dataWindow", width, height);
					WriteBox(bw, "displayWindow", width, height);
					WriteAttr(bw, "lineOrder", "lineOrder", new byte[] { 0 });
					WriteAttr(bw, "pixelAspectRatio", "float", FloatBytes(1f));
					WriteAttr(bw, "screenWindowCenter", "v2f", Concat(FloatBytes(0f), FloatBytes(0f)));
					WriteAttr(bw, "screenWindowWidth", "float", FloatBytes(1f));
					WriteCryptomatte(bw, "ViewLayer.CryptoObject", manifestKeys);
					WriteCryptomatte(bw, "ViewLayer.CryptoMaterial", materialKeys);
					WriteCryptomatte(bw, "ViewLayer.CryptoAsset", assetKeys);
					bw.Write((byte)0);
					bw.Flush();

					int scanBytes = width * channels.Count * 4;
					int chunkLines = 16;
					int chunks = (height + chunkLines - 1) / chunkLines;
					long tablePos = file.Position;
					long[] offsets = new long[chunks];
					for (int i = 0; i < chunks; i++) bw.Write(0L);
					bw.Flush();
					var raw = new byte[chunkLines * scanBytes];
					for (int chunk = 0; chunk < chunks; chunk++) {
						int y0 = chunk * chunkLines;
						int lines = Math.Min(chunkLines, height - y0);
						int rawBytes = lines * scanBytes;
						int filled = 0;
						for (int line = 0; line < lines; line++) {
							int y = y0 + line;
							int srcY = height - 1 - y;
							for (int c = 0; c < channels.Count; c++) {
								for (int x = 0; x < width; x++) {
									int p = srcY * width + x;
									float value = Sample(channels[c], p, idBottomUp, coverageBottomUp, materialBottomUp, assetBottomUp);
									byte[] bits = BitConverter.GetBytes(value);
									Buffer.BlockCopy(bits, 0, raw, filled, 4);
									filled += 4;
								}
							}
						}
						byte[] packed = ZlibCompress(ExrZipReorder(raw, rawBytes));
						offsets[chunk] = file.Position;
						bw.Write(y0);
						bw.Write(packed.Length);
						bw.Write(packed);
					}
					bw.Flush();
					file.Position = tablePos;
					for (int chunk = 0; chunk < chunks; chunk++) bw.Write(offsets[chunk]);
					bw.Flush();
				}
			}
			File.WriteAllText(Path.ChangeExtension(path, ".json"), "{\"coverage\":\"hard\"}\n");
		}

		public static void ZipSelfCheck() {
			byte[] raw = { 1, 2, 3, 4, 9, 8, 7, 200, 0, 15 };
			byte[] ordered = ExrZipReorder(raw, raw.Length);
			byte[] back = ExrZipUndo(ordered);
			for (int i = 0; i < raw.Length; i++) {
				if (back[i] != raw[i]) throw new InvalidOperationException("zip reorder");
			}
			byte[] zipped = ZlibCompress(ordered);
			byte[] inflated = ZlibInflate(zipped);
			for (int i = 0; i < ordered.Length; i++) {
				if (inflated[i] != ordered[i]) throw new InvalidOperationException("zlib");
			}
		}

		static float Sample(string channel, int p, float[] id, float[] coverage, float[] material, float[] asset) {
			bool coverageChannel = channel.EndsWith("00.g", StringComparison.Ordinal);
			bool idChannel = channel.EndsWith("00.r", StringComparison.Ordinal);
			if (channel.IndexOf("CryptoObject", StringComparison.Ordinal) >= 0) {
				if (idChannel) return id[p];
				if (coverageChannel) return coverage[p];
			} else if (channel.IndexOf("CryptoMaterial", StringComparison.Ordinal) >= 0 && material != null) {
				if (idChannel) return material[p];
				if (coverageChannel) return coverage[p];
			} else if (channel.IndexOf("CryptoAsset", StringComparison.Ordinal) >= 0 && asset != null) {
				if (idChannel) return asset[p];
				if (coverageChannel) return coverage[p];
			}
			return 0f;
		}

		static byte[] ExrZipReorder(byte[] input, int count) {
			byte[] tmp = new byte[count];
			int t1 = 0;
			int t2 = (count + 1) / 2;
			int i = 0;
			while (true) {
				if (i < count) tmp[t1++] = input[i++];
				else break;
				if (i < count) tmp[t2++] = input[i++];
				else break;
			}
			byte prev = tmp[0];
			for (int k = 1; k < count; k++) {
				byte cur = tmp[k];
				tmp[k] = (byte)(cur - prev + 128);
				prev = cur;
			}
			return tmp;
		}

		static byte[] ExrZipUndo(byte[] input) {
			int count = input.Length;
			byte[] tmp = (byte[])input.Clone();
			byte prev = tmp[0];
			for (int k = 1; k < count; k++) {
				byte d = tmp[k];
				byte cur = (byte)(prev + d - 128);
				tmp[k] = cur;
				prev = cur;
			}
			byte[] output = new byte[count];
			int t1 = 0;
			int half = (count + 1) / 2;
			int t2 = half;
			int o = 0;
			while (o < count) {
				if (t1 < half) output[o++] = tmp[t1++];
				if (o < count && t2 < count) output[o++] = tmp[t2++];
			}
			return output;
		}

		static byte[] ZlibInflate(byte[] zlib) {
			using (var input = new MemoryStream(zlib, 2, zlib.Length - 6))
			using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
			using (var output = new MemoryStream()) {
				deflate.CopyTo(output);
				return output.ToArray();
			}
		}

		static byte[] ZlibCompress(byte[] raw) {
			using (var ms = new MemoryStream()) {
				ms.WriteByte(0x78);
				ms.WriteByte(0x01);
				using (var deflate = new DeflateStream(ms, CompressionLevel.Fastest, true))
					deflate.Write(raw, 0, raw.Length);
				uint adler = Adler32(raw);
				ms.WriteByte((byte)(adler >> 24));
				ms.WriteByte((byte)(adler >> 16));
				ms.WriteByte((byte)(adler >> 8));
				ms.WriteByte((byte)adler);
				return ms.ToArray();
			}
		}

		static uint Adler32(byte[] data) {
			uint a = 1;
			uint b = 0;
			for (int i = 0; i < data.Length; i++) {
				a = (a + data[i]) % 65521u;
				b = (b + a) % 65521u;
			}
			return (b << 16) | a;
		}

		static void AddZeroRankSet(List<string> channels, string layer) {
			foreach (string rank in new[] { "00", "01", "02" }) {
				channels.Add(layer + rank + ".r");
				channels.Add(layer + rank + ".g");
				channels.Add(layer + rank + ".b");
				channels.Add(layer + rank + ".a");
			}
		}

		static void WriteCryptomatte(BinaryWriter bw, string layerName, IList<string> keys) {
			string layerKey = CryptomatteHash.LayerHash(layerName);
			string prefix = "cryptomatte/" + layerKey + "/";
			WriteStringAttr(bw, prefix + "name", layerName);
			WriteStringAttr(bw, prefix + "hash", "MurmurHash3_32");
			WriteStringAttr(bw, prefix + "conversion", "uint32_to_float32");
			var sb = new StringBuilder();
			sb.Append('{');
			if (keys != null) {
				for (int i = 0; i < keys.Count; i++) {
					if (i > 0) sb.Append(',');
					string name = keys[i];
					string hex = CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits(name));
					sb.Append('"').Append(Escape(name)).Append("\":\"").Append(hex).Append('"');
				}
			}
			sb.Append('}');
			WriteStringAttr(bw, prefix + "manifest", sb.ToString());
		}

		static string Escape(string name) {
			return (name ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
		}

		static void WriteChlist(BinaryWriter w, List<string> channels) {
			foreach (string name in channels) {
				WriteCString(w, name);
				w.Write(2); // OpenEXR FLOAT. 1 is HALF and destroys the hash bits.
				w.Write((byte)0);
				w.Write((byte)0);
				w.Write((byte)0);
				w.Write((byte)0);
				w.Write(1);
				w.Write(1);
			}
			w.Write((byte)0);
		}

		static void WriteBox(BinaryWriter bw, string name, int width, int height) {
			using (var ms = new MemoryStream())
			using (var w = new BinaryWriter(ms)) {
				w.Write(0);
				w.Write(0);
				w.Write(width - 1);
				w.Write(height - 1);
				WriteAttr(bw, name, "box2i", ms.ToArray());
			}
		}

		static void WriteStringAttr(BinaryWriter bw, string name, string value) {
			WriteAttr(bw, name, "string", Encoding.UTF8.GetBytes(value ?? ""));
		}

		static void WriteAttr(BinaryWriter bw, string name, string type, byte[] data) {
			WriteCString(bw, name);
			WriteCString(bw, type);
			bw.Write(data.Length);
			bw.Write(data);
		}

		static void WriteCString(BinaryWriter w, string value) {
			byte[] bytes = Encoding.UTF8.GetBytes(value ?? "");
			w.Write(bytes);
			w.Write((byte)0);
		}

		static byte[] FloatBytes(float value) {
			return BitConverter.GetBytes(value);
		}

		static byte[] Concat(byte[] a, byte[] b) {
			byte[] both = new byte[a.Length + b.Length];
			Buffer.BlockCopy(a, 0, both, 0, a.Length);
			Buffer.BlockCopy(b, 0, both, a.Length, b.Length);
			return both;
		}
	}
}
