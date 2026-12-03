using System;
using System.IO;
using System.Text;
using System.IO.Compression;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {
	public class SpzGoMeshStreamContractTests {
		[Test]
		public void V1Packet_GzipFramesConvertedGeometryAndReversedWinding() {
			bool hadOrder = PlayerPrefs.HasKey(ExportAxisSettings.AxisOrderPrefKey);
			bool hadX = PlayerPrefs.HasKey(ExportAxisSettings.FlipXPrefKey);
			bool hadY = PlayerPrefs.HasKey(ExportAxisSettings.FlipYPrefKey);
			bool hadZ = PlayerPrefs.HasKey(ExportAxisSettings.FlipZPrefKey);
			int oldOrder = PlayerPrefs.GetInt(ExportAxisSettings.AxisOrderPrefKey, 0);
			int oldX = PlayerPrefs.GetInt(ExportAxisSettings.FlipXPrefKey, 0);
			int oldY = PlayerPrefs.GetInt(ExportAxisSettings.FlipYPrefKey, 0);
			int oldZ = PlayerPrefs.GetInt(ExportAxisSettings.FlipZPrefKey, 0);
			ExportAxisSettings.Order = ExportAxisSettings.AxisOrder.XYZ;
			ExportAxisSettings.FlipX = false;
			ExportAxisSettings.FlipY = false;
			ExportAxisSettings.FlipZ = false;
			var root = new GameObject("Root");
			var child = new GameObject("Triangle");
			child.transform.SetParent(root.transform, false);
			child.transform.localPosition = new Vector3(10f, 20f, 30f);
			var filter = child.AddComponent<MeshFilter>();
			child.AddComponent<MeshRenderer>();
			var mesh = new Mesh {
				name = "TriangleMesh",
				vertices = new[] {
					new Vector3(1f, 2f, 3f),
					new Vector3(4f, 5f, 6f),
					new Vector3(7f, 8f, 9f),
				},
				uv = new[] { Vector2.zero, Vector2.right, Vector2.up },
				triangles = new[] { 0, 1, 2 },
			};
			filter.sharedMesh = mesh;

			try {
				Assert.That(
					SpzGoMeshStream.TryBuildPacket(root, true, out var packet, out var meshCount, out var error),
					Is.True,
					error);
				Assert.That(meshCount, Is.EqualTo(1));

				using var framed = new BinaryReader(new MemoryStream(packet));
				Assert.That(framed.ReadBytes(8), Is.EqualTo(new byte[] {
					(byte)'S', (byte)'P', (byte)'Z', (byte)'M', (byte)'S', (byte)'H', 0, 0
				}));
				Assert.That(framed.ReadUInt16(), Is.EqualTo(SpzGoMeshStream.ProtocolVersion));
				Assert.That(framed.ReadUInt16(), Is.EqualTo(SpzGoMeshStream.CodecGzipFast));
				uint rawSize = framed.ReadUInt32();
				uint wireSize = framed.ReadUInt32();
				Assert.That(framed.ReadUInt32(), Is.EqualTo(1u));
				byte[] wire = framed.ReadBytes((int)wireSize);

				byte[] raw;
				using (var output = new MemoryStream()) {
					using (var gzip = new GZipStream(new MemoryStream(wire), CompressionMode.Decompress))
						gzip.CopyTo(output);
					raw = output.ToArray();
				}
				Assert.That(raw.Length, Is.EqualTo((int)rawSize));
				using var reader = new BinaryReader(new MemoryStream(raw));
				ushort nameBytes = reader.ReadUInt16();
				Assert.That(reader.ReadUInt16(), Is.EqualTo((ushort)SpzGoMeshStream.MeshFlagUv0));
				Assert.That(reader.ReadUInt32(), Is.EqualTo(3u));
				Assert.That(reader.ReadUInt32(), Is.EqualTo(3u));
				Assert.That(System.Text.Encoding.UTF8.GetString(reader.ReadBytes(nameBytes)), Is.EqualTo("Triangle"));

				// Unity world (11,22,33) -> Blender direct (x,z,y).
				Assert.That(reader.ReadSingle(), Is.EqualTo(11f));
				Assert.That(reader.ReadSingle(), Is.EqualTo(33f));
				Assert.That(reader.ReadSingle(), Is.EqualTo(22f));
				reader.BaseStream.Position += 2 * 3 * sizeof(float);
				Assert.That(reader.ReadUInt32(), Is.EqualTo(2u));
				Assert.That(reader.ReadUInt32(), Is.EqualTo(1u));
				Assert.That(reader.ReadUInt32(), Is.EqualTo(0u));
			} finally {
				RestorePref(ExportAxisSettings.AxisOrderPrefKey, hadOrder, oldOrder);
				RestorePref(ExportAxisSettings.FlipXPrefKey, hadX, oldX);
				RestorePref(ExportAxisSettings.FlipYPrefKey, hadY, oldY);
				RestorePref(ExportAxisSettings.FlipZPrefKey, hadZ, oldZ);
				UnityEngine.Object.DestroyImmediate(mesh);
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		static void RestorePref(string key, bool hadValue, int value) {
			if (hadValue) PlayerPrefs.SetInt(key, value);
			else PlayerPrefs.DeleteKey(key);
		}

		[Test]
		public void V1Packet_UserFlipMapsVerticesAndCorrectsWindingParity() {
			bool hadOrder = PlayerPrefs.HasKey(ExportAxisSettings.AxisOrderPrefKey);
			bool hadX = PlayerPrefs.HasKey(ExportAxisSettings.FlipXPrefKey);
			bool hadY = PlayerPrefs.HasKey(ExportAxisSettings.FlipYPrefKey);
			bool hadZ = PlayerPrefs.HasKey(ExportAxisSettings.FlipZPrefKey);
			int oldOrder = PlayerPrefs.GetInt(ExportAxisSettings.AxisOrderPrefKey, 0);
			int oldX = PlayerPrefs.GetInt(ExportAxisSettings.FlipXPrefKey, 0);
			int oldY = PlayerPrefs.GetInt(ExportAxisSettings.FlipYPrefKey, 0);
			int oldZ = PlayerPrefs.GetInt(ExportAxisSettings.FlipZPrefKey, 0);
			var root = new GameObject("Root");
			var child = new GameObject("Triangle");
			child.transform.SetParent(root.transform, false);
			var filter = child.AddComponent<MeshFilter>();
			child.AddComponent<MeshRenderer>();
			var mesh = new Mesh {
				vertices = new[] { new Vector3(1f, 2f, 3f), Vector3.zero, Vector3.one },
				triangles = new[] { 0, 1, 2 },
			};
			filter.sharedMesh = mesh;
			try {
				ExportAxisSettings.Order = ExportAxisSettings.AxisOrder.XYZ;
				ExportAxisSettings.FlipX = true;
				ExportAxisSettings.FlipY = false;
				ExportAxisSettings.FlipZ = false;
				Assert.That(SpzGoMeshStream.TryBuildPacket(root, false, out var packet, out _, out var error),
					Is.True, error);
				using var reader = new BinaryReader(new MemoryStream(packet));
				reader.BaseStream.Position = SpzGoMeshStream.HeaderBytes;
				ushort nameBytes = reader.ReadUInt16();
				reader.ReadUInt16();
				reader.ReadUInt32();
				reader.ReadUInt32();
				reader.ReadBytes(nameBytes);
				Assert.That(reader.ReadSingle(), Is.EqualTo(-1f));
				Assert.That(reader.ReadSingle(), Is.EqualTo(3f));
				Assert.That(reader.ReadSingle(), Is.EqualTo(2f));
				reader.BaseStream.Position += 2 * 3 * sizeof(float);
				Assert.That(reader.ReadUInt32(), Is.EqualTo(0u), "one extra flip cancels the standard winding reversal");
				Assert.That(reader.ReadUInt32(), Is.EqualTo(1u));
				Assert.That(reader.ReadUInt32(), Is.EqualTo(2u));
			} finally {
				RestorePref(ExportAxisSettings.AxisOrderPrefKey, hadOrder, oldOrder);
				RestorePref(ExportAxisSettings.FlipXPrefKey, hadX, oldX);
				RestorePref(ExportAxisSettings.FlipYPrefKey, hadY, oldY);
				RestorePref(ExportAxisSettings.FlipZPrefKey, hadZ, oldZ);
				UnityEngine.Object.DestroyImmediate(mesh);
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		[Test]
		public void V1Packet_RejectsMissingGeometry() {
			var root = new GameObject("Empty");
			try {
				Assert.That(
					SpzGoMeshStream.TryBuildPacket(root, false, out _, out _, out var error),
					Is.False);
				Assert.That(error, Does.Contain("no visible readable"));
			} finally {
				UnityEngine.Object.DestroyImmediate(root);
			}
		}

		[Test]
		public void RawPayloadSize_IsPreflightedWithoutAllocatingHugeBuffers() {
			var calculate = typeof(SpzGoMeshStream)
				.GetMethod("CalculateMeshRawBytes", BindingFlags.Static | BindingFlags.NonPublic);
			long bytes = (long)calculate.Invoke(null, new object[] {
				SpzGoMeshStream.MaxNameBytes,
				int.MaxValue,
				int.MaxValue,
				true,
			});
			Assert.That(bytes, Is.GreaterThan(SpzGoMeshStream.MaxRawBytes));

			string source = File.ReadAllText(
				Path.Combine(Application.dataPath, "_gm/Features/AddonSystem/SpzGoMeshStream.cs"));
			int preflightAt = source.IndexOf("projectedRawBytes > MaxRawBytes", System.StringComparison.Ordinal);
			int firstVertexWriteAt = source.IndexOf("writer.Write(output.x)", System.StringComparison.Ordinal);
			Assert.That(preflightAt, Is.GreaterThan(0));
			Assert.That(firstVertexWriteAt, Is.GreaterThan(preflightAt));
		}

		[Test]
		public void TrySendPacket_RejectsNonLoopbackHosts() {
			Assert.That(SpzGoMeshStream.IsLoopbackHost("127.0.0.1"), Is.True);
			Assert.That(SpzGoMeshStream.IsLoopbackHost("localhost"), Is.True);
			Assert.That(SpzGoMeshStream.IsLoopbackHost("::1"), Is.True);
			Assert.That(SpzGoMeshStream.IsLoopbackHost("8.8.8.8"), Is.False);
			Assert.That(
				SpzGoMeshStream.TrySendPacket("8.8.8.8", SpzGoMeshStream.DefaultPort, new byte[SpzGoMeshStream.HeaderBytes], out var error),
				Is.False);
			Assert.That(error, Does.Contain("loopback"));
		}

		[Test]
		public void StreamCommand_RefusesWhileTextureExportOwnsSavePipeline() {
			var saveGo = new GameObject("Save");
			var fastGo = new GameObject("FastPath");
			var save = saveGo.AddComponent<Save_MGR>();
			var fast = fastGo.AddComponent<FastPath_API>();
			var instanceField = typeof(Save_MGR)
				.GetField("<instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
			var previousSave = Save_MGR.instance;
			try {
				instanceField.SetValue(null, save);
				typeof(FastPath_API)
					.GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic)
					.SetValue(fast, true);
				typeof(Save_MGR)
					.GetProperty("_isSaving", BindingFlags.Instance | BindingFlags.Public)
					.SetValue(save, true);

				Assert.That(
					fast.StreamCurrentModelToBlender(
						"127.0.0.1", SpzGoMeshStream.DefaultPort, true, out _, out var error),
					Is.False);
				Assert.That(error, Does.Contain("in progress"));
			} finally {
				instanceField.SetValue(null, previousSave);
				UnityEngine.Object.DestroyImmediate(fastGo);
				UnityEngine.Object.DestroyImmediate(saveGo);
			}
		}

		[Test]
		public void ConnectTimeout_ClosesTheClientBeforeReturning() {
			string src = File.ReadAllText(Path.GetFullPath(
				"Assets/_gm/Features/AddonSystem/SpzGoMeshStream.cs"));
			int wait = src.IndexOf("AsyncWaitHandle.WaitOne", StringComparison.Ordinal);
			Assert.That(wait, Is.GreaterThanOrEqualTo(0));
			string window = src.Substring(wait, Math.Min(400, src.Length - wait));
			int close = window.IndexOf("client.Close()", StringComparison.Ordinal);
			int ret = window.IndexOf("return false", StringComparison.Ordinal);
			Assert.That(close, Is.GreaterThanOrEqualTo(0), "a timed-out connect must close the socket");
			Assert.That(ret, Is.GreaterThan(close));
		}

		[Test]
		public void TruncateUtf8_DoesNotSplitACodePoint() {
			byte[] euro = Encoding.UTF8.GetBytes("a\u20ACb");
			Assert.That(Encoding.UTF8.GetString(SpzGoMeshStream.TruncateUtf8(euro, 3)), Is.EqualTo("a"));
			Assert.That(Encoding.UTF8.GetString(SpzGoMeshStream.TruncateUtf8(euro, 4)), Is.EqualTo("a\u20AC"));
			Assert.That(SpzGoMeshStream.TruncateUtf8(Encoding.UTF8.GetBytes("abcd"), 2),
				Is.EqualTo(new byte[] { (byte)'a', (byte)'b' }));
			Assert.That(SpzGoMeshStream.TruncateUtf8(euro, euro.Length), Is.EqualTo(euro));
		}

		[Test]
		public void StreamBuild_AppliesBlenderHostBasisBeforeSnapshot() {
			string src = File.ReadAllText(Path.GetFullPath(
				"Assets/_gm/Features/3D Models/ModelsHandler_3D.cs"));
			int method = src.IndexOf("bool TryStreamCurrentModelToBlender", StringComparison.Ordinal);
			Assert.That(method, Is.GreaterThanOrEqualTo(0));
			string body = src.Substring(method, Math.Min(1200, src.Length - method));
			int apply = body.IndexOf("ApplyExportBasisToShared( SpzGoHosts.BlenderId )", StringComparison.Ordinal);
			int build = body.IndexOf("TryBuildPacket(", StringComparison.Ordinal);
			Assert.That(apply, Is.GreaterThanOrEqualTo(0), "stream must push Blender's stored axis basis");
			Assert.That(build, Is.GreaterThan(apply), "basis must be applied before the packet snapshots it");
		}
	}
}
