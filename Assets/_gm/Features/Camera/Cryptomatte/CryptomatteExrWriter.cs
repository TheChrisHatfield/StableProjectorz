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

		public static void WriteObjectMatte(string path, int width, int height, float[] idBottomUp, float[] coverageBottomUp, IList<string> manifestKeys, float[] materialBottomUp = null, float[] assetBottomUp = null, IList<string> materialKeys = null, IList<string> assetKeys = null, float[] combinedBottomUp = null) {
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
			if (combinedBottomUp == null)
				combinedBottomUp = new float[width * height * 4];
			else if (combinedBottomUp.Length != width * height * 4)
				throw new ArgumentException("combined buffer size");

			var channels = new List<string>(ObjectChannels);
			AddZeroRankSet(channels, "ViewLayer.CryptoMaterial");
			AddZeroRankSet(channels, "ViewLayer.CryptoAsset");
			channels.Add("ViewLayer.Combined.A");
			channels.Add("ViewLayer.Combined.B");
			channels.Add("ViewLayer.Combined.G");
			channels.Add("ViewLayer.Combined.R");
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
					var one = new float[1];
					var roles = new int[channels.Count];
					for (int c = 0; c < channels.Count; c++) roles[c] = ChannelRole(channels[c]);
					for (int chunk = 0; chunk < chunks; chunk++) {
						int y0 = chunk * chunkLines;
						int lines = Math.Min(chunkLines, height - y0);
						int rawBytes = lines * scanBytes;
						int filled = 0;
						for (int line = 0; line < lines; line++) {
							int y = y0 + line;
							int srcY = height - 1 - y;
							for (int c = 0; c < channels.Count; c++) {
								int role = roles[c];
								for (int x = 0; x < width; x++) {
									int p = srcY * width + x;
									one[0] = SampleRole(role, p, idBottomUp, coverageBottomUp, materialBottomUp, assetBottomUp, combinedBottomUp);
									Buffer.BlockCopy(one, 0, raw, filled, 4);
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

		static int ChannelRole(string channel) {
			if (channel.StartsWith("ViewLayer.Combined.", StringComparison.Ordinal)) {
				if (channel.EndsWith(".R", StringComparison.Ordinal)) return 5;
				if (channel.EndsWith(".G", StringComparison.Ordinal)) return 6;
				if (channel.EndsWith(".B", StringComparison.Ordinal)) return 7;
				if (channel.EndsWith(".A", StringComparison.Ordinal)) return 8;
			}
			bool coverageChannel = channel.EndsWith("00.g", StringComparison.Ordinal);
			bool idChannel = channel.EndsWith("00.r", StringComparison.Ordinal);
			if (channel.IndexOf("CryptoObject", StringComparison.Ordinal) >= 0) {
				if (idChannel) return 1;
				if (coverageChannel) return 2;
			} else if (channel.IndexOf("CryptoMaterial", StringComparison.Ordinal) >= 0) {
				if (idChannel) return 3;
				if (coverageChannel) return 2;
			} else if (channel.IndexOf("CryptoAsset", StringComparison.Ordinal) >= 0) {
				if (idChannel) return 4;
				if (coverageChannel) return 2;
			}
			return 0;
		}

		static float SampleRole(int role, int p, float[] id, float[] coverage, float[] material, float[] asset, float[] combined) {
			if (role == 1) return id[p];
			if (role == 2) return coverage[p];
			if (role == 3 && material != null) return material[p];
			if (role == 4 && asset != null) return asset[p];
			if (role >= 5 && role <= 8 && combined != null) return combined[p * 4 + (role - 5)];
			return 0f;
		}

		static float Sample(string channel, int p, float[] id, float[] coverage, float[] material, float[] asset, float[] combined) {
			return SampleRole(ChannelRole(channel), p, id, coverage, material, asset, combined);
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
			if (zlib == null || zlib.Length < 8)
				throw new InvalidDataException("EXR ZIP block is truncated");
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
				int written = 0;
				for (int i = 0; i < keys.Count; i++) {
					string name = keys[i];
					if (string.IsNullOrEmpty(name)) continue;
					if (written > 0) sb.Append(',');
					string hex = CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits(name));
					sb.Append('"').Append(Escape(name)).Append("\":\"").Append(hex).Append('"');
					written++;
				}
			}
			sb.Append('}');
			byte[] manifestBytes = Encoding.UTF8.GetBytes(sb.ToString());
			if (manifestBytes.Length > 8 * 1024 * 1024)
				throw new InvalidOperationException("cryptomatte manifest does not fit in one EXR string");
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

		public struct LayerRead {
			public string Name;
			public string Hash;
			public string Conversion;
			public int RankCount;
			public string[] Names;
			public string[] Hexes;
			public string[] NamesInPixels;
			public int IdsFoundInPixels;
			public int UniqueIdCount;
			public int LeftoverIdCount;
		}

		public struct ManifestRead {
			public string LayerName;
			public string FirstName;
			public string FirstHex;
			public int NameCount;
			public int RankCount;
			public int IdsFoundInPixels;
			public int UniqueIdCount;
			public int LeftoverIdCount;
			public string[] NamesInPixels;
			public string[] ManifestNames;
			public string[] ManifestHexes;
			public bool PixelsDecoded;
			public bool HasCombined;
			public int Width;
			public int Height;
			public LayerRead[] Layers;
		}

		/// <summary>
		/// Load one cryptomatte EXR the way the CoCo loader interprets it:
		/// part 0 header buckets, every cryptomatte layer's manifest, and
		/// rank channels in id/coverage order. Hash floats are not normalized.
		/// </summary>
		public static ManifestRead ReadObjectManifest(string path) {
			return ReadObjectManifest(path, true);
		}

		public static ManifestRead ReadObjectManifest(string path, bool scanPixels) {
			DecodedExr decoded = DecodeExr(path, scanPixels);
			return ManifestFromDecoded(decoded);
		}

		struct DecodedExr {
			public Dictionary<string, byte[]> Attrs;
			public List<string> Channels;
			public int Width;
			public int Height;
			public byte[] Pixels;
			public bool Decoded;
		}

		static DecodedExr DecodeExr(string path, bool scanPixels) {
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				throw new FileNotFoundException("cryptomatte EXR is missing", path);
			using (var file = File.OpenRead(path))
			using (var br = new BinaryReader(file)) {
				if (br.ReadInt32() != 20000630)
					throw new InvalidDataException("not an OpenEXR file");
				int version = br.ReadInt32();
				if ((version & 0x1000) != 0)
					throw new InvalidDataException("multipart EXR is not this reader; cryptomatte is on part 0");
				var attrs = new Dictionary<string, byte[]>();
				while (true) {
					string name = ReadCString(br);
					if (name.Length == 0) break;
					ReadCString(br);
					int size = br.ReadInt32();
					attrs[name] = br.ReadBytes(size);
				}
				if (!attrs.TryGetValue("dataWindow", out byte[] box) || box.Length < 16)
					throw new InvalidDataException("dataWindow is missing");
				if (!attrs.TryGetValue("channels", out byte[] chlist))
					throw new InvalidDataException("channel list is missing");
				List<string> fileChannels = ReadChlist(chlist);
				int width = BitConverter.ToInt32(box, 8) - BitConverter.ToInt32(box, 0) + 1;
				int height = BitConverter.ToInt32(box, 12) - BitConverter.ToInt32(box, 4) + 1;
				byte[] pixels = null;
				bool decoded = false;
				if (scanPixels) {
					pixels = ReadZipPixels(file, br, width, height, fileChannels.Count);
					decoded = pixels != null && pixels.Length == width * height * fileChannels.Count * 4;
				}
				return new DecodedExr {
					Attrs = attrs,
					Channels = fileChannels,
					Width = width,
					Height = height,
					Pixels = pixels,
					Decoded = decoded,
				};
			}
		}

		static ManifestRead ManifestFromDecoded(DecodedExr decoded) {
			var layers = ReadLayers(decoded.Attrs);
			LayerRead objectLayer = new LayerRead();
			bool foundObject = false;
			for (int i = 0; i < layers.Count; i++) {
				if (layers[i].Name.IndexOf("CryptoObject", StringComparison.Ordinal) < 0) continue;
				objectLayer = layers[i];
				foundObject = true;
				break;
			}
			if (!foundObject)
				throw new InvalidDataException("object cryptomatte header is missing");
			if (objectLayer.Names == null || objectLayer.Names.Length == 0)
				throw new InvalidDataException("object manifest is empty");
			bool hasCombined = false;
			for (int c = 0; c < decoded.Channels.Count; c++) {
				if (decoded.Channels[c] == "ViewLayer.Combined.R") { hasCombined = true; break; }
			}
			for (int i = 0; i < layers.Count; i++) {
				LayerRead layer = layers[i];
				List<int> rankChannels = RankChannels(decoded.Channels, layer.Name);
				layer.RankCount = rankChannels.Count / 4;
				if (decoded.Decoded) {
					layer.IdsFoundInPixels = CountIdsInPixels(decoded.Pixels, decoded.Width, decoded.Height, decoded.Channels, rankChannels, layer.Hexes);
					HashSet<uint> seen;
					CountPixelIdStats(decoded.Pixels, decoded.Width, decoded.Height, decoded.Channels, rankChannels, layer.Hexes, out layer.UniqueIdCount, out layer.LeftoverIdCount, out seen);
					layer.NamesInPixels = NamesSeenInPixels(layer.Names, layer.Hexes, seen);
				}
				layers[i] = layer;
				if (layer.Name == objectLayer.Name) objectLayer = layer;
			}
			string[] inPixels = objectLayer.NamesInPixels ?? new string[0];
			string[] manifestNames = objectLayer.Names ?? new string[0];
			string[] manifestHexes = objectLayer.Hexes ?? new string[0];
			string firstName = manifestNames.Length > 0 ? manifestNames[0] : (inPixels.Length > 0 ? inPixels[0] : "");
			return new ManifestRead {
				LayerName = objectLayer.Name,
				FirstName = firstName,
				FirstHex = HexForName(manifestNames, manifestHexes, firstName),
				NameCount = manifestNames.Length,
				RankCount = objectLayer.RankCount,
				IdsFoundInPixels = objectLayer.IdsFoundInPixels,
				UniqueIdCount = objectLayer.UniqueIdCount,
				LeftoverIdCount = objectLayer.LeftoverIdCount,
				NamesInPixels = inPixels,
				ManifestNames = manifestNames,
				ManifestHexes = manifestHexes,
				PixelsDecoded = decoded.Decoded,
				HasCombined = hasCombined,
				Width = decoded.Width,
				Height = decoded.Height,
				Layers = layers.ToArray(),
			};
		}

		/// <summary>
		/// Object names from the Psyop cryptomatte header JSON (name → hash hex), not from in-memory notes.
		/// </summary>
		public static string[] ObjectManifestNames(ManifestRead read) {
			if (read.ManifestNames != null && read.ManifestNames.Length > 0)
				return read.ManifestNames;
			if (read.Layers != null) {
				for (int i = 0; i < read.Layers.Length; i++) {
					if (read.Layers[i].Name == null || read.Layers[i].Name.IndexOf("CryptoObject", StringComparison.Ordinal) < 0)
						continue;
					if (read.Layers[i].Names != null && read.Layers[i].Names.Length > 0)
						return read.Layers[i].Names;
				}
			}
			return read.NamesInPixels ?? new string[0];
		}

		public static string[] ObjectManifestHexes(ManifestRead read) {
			if (read.ManifestHexes != null && read.ManifestHexes.Length > 0)
				return read.ManifestHexes;
			if (read.Layers != null) {
				for (int i = 0; i < read.Layers.Length; i++) {
					if (read.Layers[i].Name == null || read.Layers[i].Name.IndexOf("CryptoObject", StringComparison.Ordinal) < 0)
						continue;
					if (read.Layers[i].Hexes != null && read.Layers[i].Hexes.Length > 0)
						return read.Layers[i].Hexes;
				}
			}
			return new string[0];
		}

		public static void ReadObjectAndPackC6(string path, bool normalizeId, out ManifestRead read, out CryptoC6 c6) {
			ReadObjectAndPackC6(path, normalizeId, true, out read, out c6);
		}

		public static void ReadObjectAndPackC6(string path, bool normalizeId, bool requireCoverage, out ManifestRead read, out CryptoC6 c6) {
			DecodedExr decoded = DecodeExr(path, true);
			read = ManifestFromDecoded(decoded);
			c6 = PackFromDecoded(decoded, normalizeId, requireCoverage);
		}

		/// <summary>
		/// Converter Strategy A: L=3 → C=6 (id,cov)×3 from CryptoObject 00.r/g, 00.b/a, 01.r/g.
		/// </summary>
		public struct CryptoC6 {
			public int Channels;
			public int Height;
			public int Width;
			public float[] Chw;
			public float Cov0Sum;
			public bool Normalized;
		}

		static readonly string[] StrategyAIdChannels = {
			"ViewLayer.CryptoObject00.r",
			"ViewLayer.CryptoObject00.b",
			"ViewLayer.CryptoObject01.r",
		};
		static readonly string[] StrategyACovChannels = {
			"ViewLayer.CryptoObject00.g",
			"ViewLayer.CryptoObject00.a",
			"ViewLayer.CryptoObject01.g",
		};

		public static CryptoC6 PackStrategyAC6(string path, bool normalizeId) {
			DecodedExr decoded = DecodeExr(path, true);
			return PackFromDecoded(decoded, normalizeId, true);
		}

		static CryptoC6 PackFromDecoded(DecodedExr decoded, bool normalizeId, bool requireCoverage) {
			if (!decoded.Decoded || decoded.Pixels == null) {
				if (!requireCoverage)
					return default;
				throw new InvalidDataException("CoCo-style pixel decode failed");
			}
			List<string> fileChannels = decoded.Channels;
			int width = decoded.Width;
			int height = decoded.Height;
			byte[] pixels = decoded.Pixels;
			if (pixels.Length != width * height * fileChannels.Count * 4) {
				if (!requireCoverage)
					return default;
				throw new InvalidDataException("CoCo-style pixel decode failed");
			}
			int plane = width * height;
			var chw = new float[6 * plane];
			float cov0 = 0f;
			for (int rank = 0; rank < 3; rank++) {
				int idCh = FindChannel(fileChannels, StrategyAIdChannels[rank]);
				int covCh = FindChannel(fileChannels, StrategyACovChannels[rank]);
				if (idCh < 0 || covCh < 0) {
					if (!requireCoverage)
						return default;
					throw new InvalidDataException("Strategy A C=6 rank " + rank + " channels are missing");
				}
				CopyChannel(pixels, width, height, fileChannels.Count, idCh, chw, rank * 2 * plane);
				CopyChannel(pixels, width, height, fileChannels.Count, covCh, chw, (rank * 2 + 1) * plane);
				if (normalizeId)
					NormalizeUint32ToUnit(chw, rank * 2 * plane, plane);
				if (rank == 0) {
					int covOff = plane;
					for (int i = 0; i < plane; i++) cov0 += chw[covOff + i];
				}
			}
			if (cov0 <= 0f && requireCoverage)
				throw new InvalidDataException("Coverage rank0 sum is 0 — cryptomatte pack looks empty");
			return new CryptoC6 {
				Channels = 6,
				Height = height,
				Width = width,
				Chw = chw,
				Cov0Sum = cov0,
				Normalized = normalizeId,
			};
		}

		public static string NpyPathBesideExr(string exrPath, string npyPrefix) {
			string dir = Path.GetDirectoryName(exrPath);
			if (string.IsNullOrEmpty(dir)) dir = ".";
			string stem = Path.GetFileNameWithoutExtension(exrPath);
			string prefix = Path.GetFileName(string.IsNullOrWhiteSpace(npyPrefix) ? "crypto_pack_c6" : npyPrefix.Trim());
			if (string.IsNullOrEmpty(prefix)) prefix = "crypto_pack_c6";
			return Path.Combine(dir, prefix + "_" + stem + ".npy");
		}

		public static void WriteNpyCHW(string path, float[] chw, int channels, int height, int width) {
			if (chw == null || channels <= 0 || height <= 0 || width <= 0)
				throw new ArgumentException("C=6 npy buffer is empty");
			if (chw.Length != channels * height * width)
				throw new ArgumentException("C=6 npy buffer size");
			string dict = "{'descr': '<f4', 'fortran_order': False, 'shape': ("
				+ channels.ToString() + ", " + height.ToString() + ", " + width.ToString() + "), }";
			int prefix = 10;
			int pad = (16 - ((prefix + dict.Length + 1) % 16)) % 16;
			string header = dict + new string(' ', pad) + "\n";
			byte[] headerBytes = Encoding.ASCII.GetBytes(header);
			if ((prefix + headerBytes.Length) % 16 != 0)
				throw new InvalidOperationException("numpy header alignment");
			using (var file = File.Create(path)) {
				file.WriteByte(0x93);
				byte[] magic = Encoding.ASCII.GetBytes("NUMPY");
				file.Write(magic, 0, magic.Length);
				file.WriteByte(1);
				file.WriteByte(0);
				file.Write(BitConverter.GetBytes((ushort)headerBytes.Length), 0, 2);
				file.Write(headerBytes, 0, headerBytes.Length);
				var raw = new byte[chw.Length * 4];
				Buffer.BlockCopy(chw, 0, raw, 0, raw.Length);
				file.Write(raw, 0, raw.Length);
			}
		}

		public static CryptoC6 ReadNpyCHW(string path) {
			if (string.IsNullOrEmpty(path) || !File.Exists(path))
				throw new FileNotFoundException("C=6 npy is missing", path);
			using (var file = File.OpenRead(path))
			using (var br = new BinaryReader(file)) {
				if (br.ReadByte() != 0x93)
					throw new InvalidDataException("npy magic is missing");
				string magic = Encoding.ASCII.GetString(br.ReadBytes(5));
				if (magic != "NUMPY")
					throw new InvalidDataException("npy magic is missing");
				int major = br.ReadByte();
				br.ReadByte();
				int hlen;
				if (major == 1) hlen = br.ReadUInt16();
				else if (major == 2) hlen = (int)br.ReadUInt32();
				else throw new InvalidDataException("npy version is not 1 or 2");
				if (hlen <= 0 || hlen > 65536)
					throw new InvalidDataException("npy header is empty");
				string header = Encoding.ASCII.GetString(br.ReadBytes(hlen));
				if (header.IndexOf("<f4", StringComparison.Ordinal) < 0)
					throw new InvalidDataException("npy is not little-endian float32");
				int open = header.IndexOf('(');
				int close = header.IndexOf(')', open);
				if (open < 0 || close <= open)
					throw new InvalidDataException("npy shape is missing");
				string[] parts = header.Substring(open + 1, close - open - 1).Split(',');
				if (parts.Length < 3)
					throw new InvalidDataException("npy shape is not (C,H,W)");
				int channels = Convert.ToInt32(parts[0].Trim());
				int height = Convert.ToInt32(parts[1].Trim());
				int width = Convert.ToInt32(parts[2].Trim());
				if (channels != 6 || height <= 0 || width <= 0)
					throw new InvalidDataException("npy is not C=6");
				int count = channels * height * width;
				byte[] raw = br.ReadBytes(checked(count * 4));
				if (raw.Length != count * 4)
					throw new InvalidDataException("npy payload is truncated");
				var chw = new float[count];
				Buffer.BlockCopy(raw, 0, chw, 0, raw.Length);
				float cov0 = 0f;
				int plane = height * width;
				for (int i = 0; i < plane; i++) cov0 += chw[plane + i];
				if (cov0 <= 0f)
					throw new InvalidDataException("npy coverage rank0 sum is 0 — C=6 pack looks empty");
				return new CryptoC6 {
					Channels = 6,
					Height = height,
					Width = width,
					Chw = chw,
					Cov0Sum = cov0,
					Normalized = false,
				};
			}
		}

		static int FindChannel(List<string> fileChannels, string wanted) {
			if (fileChannels == null || string.IsNullOrEmpty(wanted)) return -1;
			for (int i = 0; i < fileChannels.Count; i++) {
				if (string.Equals(fileChannels[i], wanted, StringComparison.OrdinalIgnoreCase))
					return i;
			}
			return -1;
		}

		static void CopyChannel(byte[] pixels, int width, int height, int channelCount, int channel, float[] dest, int destOffset) {
			int scanFloats = width * channelCount;
			int o = destOffset;
			for (int y = 0; y < height; y++) {
				int row = y * scanFloats + channel * width;
				for (int x = 0; x < width; x++) {
					dest[o++] = BitConverter.ToSingle(pixels, (row + x) * 4);
				}
			}
		}

		static void NormalizeUint32ToUnit(float[] plane, int offset, int count) {
			for (int i = 0; i < count; i++) {
				uint bits = BitConverter.ToUInt32(BitConverter.GetBytes(plane[offset + i]), 0);
				plane[offset + i] = (float)(bits / 4294967295.0);
			}
		}

		static string HexForName(string[] names, string[] hexes, string name) {
			if (hexes == null || hexes.Length == 0) return "";
			if (names != null && name != null) {
				int n = Math.Min(names.Length, hexes.Length);
				for (int i = 0; i < n; i++) {
					if (names[i] == name) return hexes[i];
				}
			}
			return hexes[0];
		}

		static List<LayerRead> ReadLayers(Dictionary<string, byte[]> attrs) {
			var buckets = new Dictionary<string, LayerRead>();
			foreach (var pair in attrs) {
				if (!pair.Key.StartsWith("cryptomatte/", StringComparison.Ordinal)) continue;
				string[] parts = pair.Key.Split('/');
				if (parts.Length < 3) continue;
				string id = parts[1];
				string key = parts[2];
				if (!buckets.TryGetValue(id, out LayerRead layer))
					layer = new LayerRead { Names = new string[0], Hexes = new string[0] };
				string text = Encoding.UTF8.GetString(pair.Value).TrimEnd('\0');
				if (key == "name") layer.Name = text;
				else if (key == "hash") layer.Hash = text;
				else if (key == "conversion") layer.Conversion = text;
				else if (key == "manifest") ParseManifest(text, out layer.Names, out layer.Hexes);
				buckets[id] = layer;
			}
			var list = new List<LayerRead>();
			foreach (var pair in buckets) {
				if (string.IsNullOrEmpty(pair.Value.Name)) continue;
				list.Add(pair.Value);
			}
			if (list.Count == 0)
				throw new InvalidDataException("cryptomatte header is missing");
			return list;
		}

		static void ParseManifest(string manifest, out string[] names, out string[] hexes) {
			var nameList = new List<string>();
			var hexList = new List<string>();
			string pending = null;
			for (int i = 0; i < manifest.Length; i++) {
				if (manifest[i] != '"') continue;
				int end = i + 1;
				var token = new StringBuilder();
				while (end < manifest.Length) {
					char c = manifest[end];
					if (c == '\\' && end + 1 < manifest.Length) {
						token.Append(manifest[end + 1]);
						end += 2;
						continue;
					}
					if (c == '"') break;
					token.Append(c);
					end++;
				}
				if (pending == null) pending = token.ToString();
				else if (IsManifestHex(token.ToString())) {
					nameList.Add(pending);
					hexList.Add(token.ToString().ToLowerInvariant());
					pending = null;
				} else {
					pending = token.ToString();
				}
				i = end;
			}
			names = nameList.ToArray();
			hexes = hexList.ToArray();
		}

		static bool IsManifestHex(string tok) {
			if (tok == null || tok.Length != 8) return false;
			for (int i = 0; i < 8; i++) {
				char c = tok[i];
				bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
				if (!hex) return false;
			}
			return true;
		}

		static List<string> ReadChlist(byte[] data) {
			var names = new List<string>();
			int i = 0;
			while (i < data.Length) {
				int start = i;
				while (i < data.Length && data[i] != 0) i++;
				if (i >= data.Length) break;
				if (i == start) break;
				names.Add(Encoding.UTF8.GetString(data, start, i - start));
				i += 1 + 4 + 4 + 4 + 4;
			}
			if (names.Count == 0)
				throw new InvalidDataException("channel list is empty");
			return names;
		}

		static byte[] ReadZipPixels(FileStream file, BinaryReader br, int width, int height, int channelCount) {
			int scanBytes = width * channelCount * 4;
			int chunks = (height + 15) / 16;
			var pixels = new byte[height * scanBytes];
			long table = file.Position;
			for (int chunk = 0; chunk < chunks; chunk++) {
				file.Position = table + chunk * 8L;
				long chunkPos = br.ReadInt64();
				file.Position = chunkPos;
				int y0 = br.ReadInt32();
				int packedLen = br.ReadInt32();
				if (packedLen < 8 || packedLen > 64 * 1024 * 1024)
					return null;
				byte[] raw;
				try {
					raw = ExrZipUndo(ZlibInflate(br.ReadBytes(packedLen)));
				} catch {
					return null;
				}
				int lines = Math.Min(16, height - y0);
				int need = lines * scanBytes;
				if (raw.Length < need)
					return null;
				Buffer.BlockCopy(raw, 0, pixels, y0 * scanBytes, need);
			}
			return pixels;
		}

		static List<int> RankChannels(List<string> fileChannels, string layerName) {
			var found = new List<int>();
			string prefix = layerName + ".";
			for (int i = 0; i < fileChannels.Count; i++) {
				if (fileChannels[i].StartsWith(prefix, StringComparison.Ordinal) || fileChannels[i].StartsWith(layerName, StringComparison.Ordinal))
					found.Add(i);
			}
			found.Sort(delegate (int a, int b) {
				return ChannelSortKey(fileChannels[a]).CompareTo(ChannelSortKey(fileChannels[b]));
			});
			return found;
		}

		static int ChannelSortKey(string channel) {
			int dot = channel.LastIndexOf('.');
			string suffix = dot >= 0 ? channel.Substring(dot + 1).ToLowerInvariant() : "";
			string stem = dot >= 0 ? channel.Substring(0, dot) : channel;
			int component = suffix.StartsWith("r", StringComparison.Ordinal) ? 0
				: suffix.StartsWith("g", StringComparison.Ordinal) ? 1
				: suffix.StartsWith("b", StringComparison.Ordinal) ? 2
				: suffix.StartsWith("a", StringComparison.Ordinal) ? 3 : 0;
			int rank = 0;
			int i = stem.Length - 1;
			int mul = 1;
			while (i >= 0 && char.IsDigit(stem[i])) {
				rank += (stem[i] - '0') * mul;
				mul *= 10;
				i--;
			}
			return rank * 4 + component;
		}

		static int CountIdsInPixels(byte[] pixels, int width, int height, List<string> fileChannels, List<int> rankChannels, string[] hexes) {
			if (hexes == null || rankChannels == null) return 0;
			int channelCount = fileChannels.Count;
			int found = 0;
			int scanFloats = width * channelCount;
			for (int h = 0; h < hexes.Length; h++) {
				if (!uint.TryParse(hexes[h], System.Globalization.NumberStyles.HexNumber, null, out uint bits))
					continue;
				bool hit = false;
				for (int c = 0; c < rankChannels.Count && !hit; c++) {
					if (!IsIdChannel(fileChannels[rankChannels[c]])) continue;
					int channel = rankChannels[c];
					for (int y = 0; y < height && !hit; y++) {
						int row = y * scanFloats + channel * width;
						for (int x = 0; x < width; x++) {
							int offset = (row + x) * 4;
							if (BitConverter.ToUInt32(pixels, offset) == bits) {
								hit = true;
								break;
							}
						}
					}
				}
				if (hit) found++;
			}
			return found;
		}

		static void CountPixelIdStats(byte[] pixels, int width, int height, List<string> fileChannels, List<int> rankChannels, string[] hexes, out int unique, out int leftover, out HashSet<uint> seen) {
			unique = 0;
			leftover = 0;
			seen = new HashSet<uint>();
			if (pixels == null || rankChannels == null || fileChannels == null) return;
			var known = new HashSet<uint>();
			if (hexes != null) {
				for (int h = 0; h < hexes.Length; h++) {
					if (uint.TryParse(hexes[h], System.Globalization.NumberStyles.HexNumber, null, out uint bits) && bits != 0)
						known.Add(bits);
				}
			}
			int channelCount = fileChannels.Count;
			int scanFloats = width * channelCount;
			for (int c = 0; c < rankChannels.Count; c++) {
				if (!IsIdChannel(fileChannels[rankChannels[c]])) continue;
				int channel = rankChannels[c];
				for (int y = 0; y < height; y++) {
					int row = y * scanFloats + channel * width;
					for (int x = 0; x < width; x++) {
						uint bits = BitConverter.ToUInt32(pixels, (row + x) * 4);
						if (bits != 0) seen.Add(bits);
					}
				}
			}
			unique = seen.Count;
			foreach (uint id in seen) {
				if (!known.Contains(id)) leftover++;
			}
		}

		static string[] NamesSeenInPixels(string[] names, string[] hexes, HashSet<uint> seen) {
			if (names == null || hexes == null || seen == null) return new string[0];
			var hit = new List<string>();
			int n = Math.Min(names.Length, hexes.Length);
			for (int i = 0; i < n; i++) {
				if (string.IsNullOrEmpty(names[i])) continue;
				if (!uint.TryParse(hexes[i], System.Globalization.NumberStyles.HexNumber, null, out uint bits) || bits == 0)
					continue;
				if (seen.Contains(bits)) hit.Add(names[i]);
			}
			return hit.ToArray();
		}

		static bool IsIdChannel(string channel) {
			int dot = channel.LastIndexOf('.');
			string suffix = dot >= 0 ? channel.Substring(dot + 1).ToLowerInvariant() : "";
			return suffix.StartsWith("r", StringComparison.Ordinal) || suffix.StartsWith("b", StringComparison.Ordinal);
		}

		static string ReadCString(BinaryReader br) {
			var bytes = new List<byte>();
			while (true) {
				byte b = br.ReadByte();
				if (b == 0) break;
				bytes.Add(b);
			}
			return Encoding.UTF8.GetString(bytes.ToArray());
		}
	}
}
