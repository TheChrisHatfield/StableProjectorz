using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using SysMatrix4x4 = System.Numerics.Matrix4x4;
using SysQuaternion = System.Numerics.Quaternion;

namespace spz.EditorTests {
	/// <summary>
	/// Multi-part model import (several objects selected in the DCC, exported together):
	/// every node must keep its placement even when Matrix4x4.Decompose refuses the matrix
	/// (mirrored / degenerate nodes), and the import albedo fallback must not clobber the
	/// per-material textures Assimp already bound.
	/// </summary>
	public sealed class MultiPartImportAlignmentContractTests {

		static void AssertVec(Vector3 actual, Vector3 expected, float tol, string what) {
			Assert.That(actual.x, Is.EqualTo(expected.x).Within(tol), what + " .x");
			Assert.That(actual.y, Is.EqualTo(expected.y).Within(tol), what + " .y");
			Assert.That(actual.z, Is.EqualTo(expected.z).Within(tol), what + " .z");
		}

		static void AssertSameRotation(Quaternion actual, Quaternion expected, string what) {
			Vector3 fA = actual * Vector3.forward, fE = expected * Vector3.forward;
			Vector3 uA = actual * Vector3.up,      uE = expected * Vector3.up;
			AssertVec(fA, fE, 1e-3f, what + " forward");
			AssertVec(uA, uE, 1e-3f, what + " up");
		}

		[Test]
		public void ManualDecompose_RoundTripsPlainTRS() {
			var q = SysQuaternion.CreateFromYawPitchRoll(0.5f, 0.2f, -0.3f);
			SysMatrix4x4 m = SysMatrix4x4.CreateScale(2f, 3f, 4f)
			               * SysMatrix4x4.CreateFromQuaternion(q)
			               * SysMatrix4x4.CreateTranslation(10f, -5f, 7f);

			AssimpLoader.DecomposeNodeMatrixManual(m, out Vector3 pos, out Quaternion rot, out Vector3 scale);

			AssertVec(pos, new Vector3(10f, -5f, 7f), 1e-4f, "translation must survive");
			AssertVec(scale, new Vector3(2f, 3f, 4f), 1e-4f, "scale must survive");
			AssertSameRotation(rot, new Quaternion(q.X, q.Y, q.Z, q.W), "rotation must survive");
		}

		[Test]
		public void ManualDecompose_MirroredNodeKeepsPositionAndNegativeScale() {
			// Mirrored duplicate parts (negative determinant) are how DCCs express geometry that
			// must look mirrored/"bi-directional". Dropping this transform strands the part.
			SysMatrix4x4 m = SysMatrix4x4.CreateScale(-1f, 1f, 1f)
			               * SysMatrix4x4.CreateTranslation(3f, 1f, -2f);

			AssimpLoader.DecomposeNodeMatrixManual(m, out Vector3 pos, out Quaternion rot, out Vector3 scale);

			AssertVec(pos, new Vector3(3f, 1f, -2f), 1e-4f, "mirrored part keeps its placement");
			Assert.That(scale.x, Is.EqualTo(-1f).Within(1e-4f), "mirror must survive as negative scale");
			AssertVec(scale, new Vector3(-1f, 1f, 1f), 1e-4f, "only one axis may flip");
			AssertSameRotation(rot, Quaternion.identity, "pure mirror has no rotation");
		}

		[Test]
		public void ManualDecompose_DegenerateAxisStillKeepsTranslation() {
			// Zero-scale axis (flattened decal nodes) makes Decompose give up entirely.
			SysMatrix4x4 m = SysMatrix4x4.CreateScale(0f, 2f, 1f)
			               * SysMatrix4x4.CreateTranslation(1f, 2f, 3f);

			AssimpLoader.DecomposeNodeMatrixManual(m, out Vector3 pos, out Quaternion rot, out Vector3 scale);

			AssertVec(pos, new Vector3(1f, 2f, 3f), 1e-4f, "translation is always honoured");
			AssertVec(scale, new Vector3(0f, 2f, 1f), 1e-4f, "degenerate axis stays degenerate");
			AssertSameRotation(rot, Quaternion.identity, "no basis -> identity rotation");
		}

		[Test]
		public void ApplyNodeTransform_AppliesPositionEvenForDegenerateMatrix() {
			// End-to-end on a real Transform. Holds whether or not this runtime's Decompose
			// happens to accept the matrix — the part must never be left at the origin.
			var go = new GameObject("node");
			try {
				SysMatrix4x4 m = SysMatrix4x4.CreateScale(0f, 1f, 1f)
				               * SysMatrix4x4.CreateTranslation(4f, 5f, 6f);
				AssimpLoader.ApplyNodeTransform(go.transform, m);
				AssertVec(go.transform.localPosition, new Vector3(4f, 5f, 6f), 1e-4f,
					"a node Decompose refuses must still be placed");
			} finally {
				Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void ApplyAlbedo_FillsOnlyMaterialsThatHaveNoUsableAlbedo() {
			Shader shader = Shader.Find("Standard");
			if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null) Assert.Inconclusive("no lit shader available in this editor");

			var root = new GameObject("root");
			var realTex = new Texture2D(8, 8);
			var dummyTex = new Texture2D(1, 1); // Assimp placeholder dummy
			var fallback = new Texture2D(16, 16);
			var matTextured = new Material(shader);
			var matDummy = new Material(shader);
			var matEmpty = new Material(shader);
			try {
				matTextured.SetTexture("_MainTex", realTex);
				matDummy.SetTexture("_MainTex", dummyTex);

				var a = new GameObject("a"); a.transform.SetParent(root.transform);
				var b = new GameObject("b"); b.transform.SetParent(root.transform);
				var c = new GameObject("c"); c.transform.SetParent(root.transform);
				a.AddComponent<MeshRenderer>().sharedMaterial = matTextured;
				b.AddComponent<MeshRenderer>().sharedMaterial = matDummy;
				c.AddComponent<MeshRenderer>().sharedMaterial = matEmpty;

				ModelsHandler3D_ImportHelper.ApplyAlbedoToImportedRenderers(root, fallback);

				Assert.That(matTextured.GetTexture("_MainTex"), Is.SameAs(realTex),
					"per-material albedo bound by the loader must not be overwritten");
				Assert.That(matDummy.GetTexture("_MainTex"), Is.SameAs(fallback),
					"Assimp 1x1 dummy is not a real albedo — fallback may replace it");
				Assert.That(matEmpty.GetTexture("_MainTex"), Is.SameAs(fallback),
					"untextured material (Blender exchange) still receives the fallback");
			} finally {
				Object.DestroyImmediate(root);
				Object.DestroyImmediate(realTex);
				Object.DestroyImmediate(dummyTex);
				Object.DestroyImmediate(fallback);
				Object.DestroyImmediate(matTextured);
				Object.DestroyImmediate(matDummy);
				Object.DestroyImmediate(matEmpty);
			}
		}

		[Test]
		public void MaterialHasUsableAlbedo_ClassifiesRealMissingAndDummy() {
			Shader shader = Shader.Find("Standard");
			if (shader == null) Assert.Inconclusive("no Standard shader available in this editor");
			var mat = new Material(shader);
			var realTex = new Texture2D(4, 4);
			var dummyTex = new Texture2D(1, 1);
			try {
				Assert.That(ModelsHandler3D_ImportHelper.MaterialHasUsableAlbedo(mat), Is.False,
					"no texture bound");
				mat.SetTexture("_MainTex", dummyTex);
				Assert.That(ModelsHandler3D_ImportHelper.MaterialHasUsableAlbedo(mat), Is.False,
					"1x1 Assimp dummy is not usable");
				mat.SetTexture("_MainTex", realTex);
				Assert.That(ModelsHandler3D_ImportHelper.MaterialHasUsableAlbedo(mat), Is.True,
					"real texture is usable");
			} finally {
				Object.DestroyImmediate(mat);
				Object.DestroyImmediate(realTex);
				Object.DestroyImmediate(dummyTex);
			}
		}

		[Test]
		public void MatchAlbedoForRenderer_UsesObjectNodeNotOnlyMeshChildName() {
			Shader shader = Shader.Find("Standard");
			if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null) Assert.Inconclusive("no lit shader available in this editor");
			var fileRoot = new GameObject("from_spz");
			var dummy = new GameObject("RootNode");
			var cube = new GameObject("Cube");
			var meshGo = new GameObject("CubeMesh");
			var cubeTex = new Texture2D(8, 8) { name = "from_spz__Cube" };
			var sphereTex = new Texture2D(8, 8) { name = "from_spz__Sphere" };
			var mat = new Material(shader);
			try {
				dummy.transform.SetParent(fileRoot.transform, false);
				cube.transform.SetParent(dummy.transform, false);
				meshGo.transform.SetParent(cube.transform, false);
				var r = meshGo.AddComponent<MeshRenderer>();
				r.sharedMaterial = mat;
				Texture2D matched = ModelsHandler3D_ImportHelper.MatchAlbedoForRenderer(
					r, new[] { cubeTex, sphereTex });
				Assert.That(matched, Is.SameAs(cubeTex),
					"Assimp mesh child names must still bind the Blender object's sidecar");
			} finally {
				Object.DestroyImmediate(fileRoot);
				Object.DestroyImmediate(cubeTex);
				Object.DestroyImmediate(sphereTex);
				Object.DestroyImmediate(mat);
			}
		}

		[Test]
		public void ScoreAlbedoNameMatch_PrefersObjectSidecar() {
			Assert.That(ModelsHandler3D_ImportHelper.StripTrailingBlenderIndex("cube_001"), Is.EqualTo("cube"));
			Assert.That(ModelsHandler3D_ImportHelper.ScoreAlbedoNameMatch("Cube.001", "from_spz__Cube"), Is.GreaterThan(0),
				"FBX 'Cube.001' must still match the Cube sidecar");
			Assert.That(ModelsHandler3D_ImportHelper.ScoreAlbedoNameMatch("Cube", "from_spz__Cube"), Is.GreaterThan(0));
			Assert.That(ModelsHandler3D_ImportHelper.ScoreAlbedoNameMatch("Cube", "from_spz__Sphere"), Is.EqualTo(0));
			Assert.That(
				ModelsHandler3D_ImportHelper.ScoreAlbedoNameMatch("Cube", "from_spz__Cube"),
				Is.GreaterThan(ModelsHandler3D_ImportHelper.ScoreAlbedoNameMatch("Cube", "from_spz")));
		}

		[Test]
		public void MatchAlbedoForRenderer_SidecarBeatsFileStemHandshake() {
			// Regression: the import root is named after the FBX stem ("from_blender"), so the
			// shared handshake "{stem}.png" scored 80 on the root — the same as the real
			// "{stem}__{object}.png" sidecar on the object node. Scan order then dealt the
			// handshake (first object's map) to every part; only the object on UDIM 1001
			// looked aligned.
			Shader shader = Shader.Find("Standard");
			if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null) Assert.Inconclusive("no lit shader available in this editor");
			var fileRoot = new GameObject("from_blender");
			var shirt = new GameObject("KEZ_SHIRT");
			var handshake = new Texture2D(8, 8) { name = "from_blender" };
			var sidecar = new Texture2D(8, 8) { name = "from_blender__KEZ_SHIRT" };
			var mat = new Material(shader);
			try {
				shirt.transform.SetParent(fileRoot.transform, false);
				var r = shirt.AddComponent<MeshRenderer>();
				r.sharedMaterial = mat;
				Assert.That(
					ModelsHandler3D_ImportHelper.MatchAlbedoForRenderer(r, new[] { handshake, sidecar }),
					Is.SameAs(sidecar), "handshake first in scan order must not claim the object");
				Assert.That(
					ModelsHandler3D_ImportHelper.MatchAlbedoForRenderer(r, new[] { sidecar, handshake }),
					Is.SameAs(sidecar), "sidecar must win regardless of scan order");
				// An object with no sidecar still falls back to the shared handshake.
				var pants = new GameObject("KEZ_PANTS");
				try {
					pants.transform.SetParent(fileRoot.transform, false);
					var rp = pants.AddComponent<MeshRenderer>();
					rp.sharedMaterial = mat;
					Assert.That(
						ModelsHandler3D_ImportHelper.MatchAlbedoForRenderer(rp, new[] { handshake, sidecar }),
						Is.SameAs(handshake), "unmatched object keeps the handshake fallback");
				} finally {
					Object.DestroyImmediate(pants);
				}
			} finally {
				Object.DestroyImmediate(fileRoot);
				Object.DestroyImmediate(handshake);
				Object.DestroyImmediate(sidecar);
				Object.DestroyImmediate(mat);
			}
		}

		[Test]
		public void NormalSlices_ClaimedByOwnerTile_NotByListPosition() {
			// Regression: normals were a positional list in renderer scan order. A part with no
			// normal shifted every later normal one slot, and no UDIM sectors were passed at all.
			var a = new Texture2D(4, 4) { name = "normal_A" };
			var b = new Texture2D(4, 4) { name = "normal_B" };
			Texture2D flat = null;
			try {
				var known = new List<UDIM_Sector> { new UDIM_Sector(1001), new UDIM_Sector(1002), new UDIM_Sector(1003) };
				// Object B (tile 1003) is listed first in the claims; object A (1001) second.
				var claims = new List<KeyValuePair<int, Texture2D>> {
					new KeyValuePair<int, Texture2D>(1003, b),
					new KeyValuePair<int, Texture2D>(1001, a),
				};
				ModelsHandler3D_ImportHelper.BuildTileAlignedNormalSlices(
					known, claims, new List<Texture2D> { a, b },
					out List<Texture2D> textures, out List<UDIM_Sector> udims);
				Assert.That(udims, Is.Not.Null, "multi-tile normals must carry UDIM sectors");
				Assert.That(textures.Count, Is.EqualTo(3), "one slice per known tile");
				Assert.That(textures[0], Is.SameAs(a), "tile 1001 keeps object A's normal");
				Assert.That(textures[2], Is.SameAs(b), "tile 1003 keeps object B's normal");
				Assert.That(textures[1], Is.Not.SameAs(a).And.Not.SameAs(b),
					"untextured 1002 gets a placeholder, not a neighbour's normal");
				flat = textures[1];
				Assert.That(flat.GetPixel(0, 0).b, Is.GreaterThan(0.9f), "placeholder is a flat normal (blue up)");
			} finally {
				Object.DestroyImmediate(a);
				Object.DestroyImmediate(b);
				if (flat != null) Object.DestroyImmediate(flat);
			}
		}

		[Test]
		public void SiblingExchangeScans_DedupeFilesSharedByHandshakeAndMeshFolders() {
			// The handshake PNG and the FBX sit in one folder; scanning both paths used to load
			// every map twice (each scan news its own Texture2D, so the texture set misses it).
			string dir = Path.Combine(Path.GetTempPath(), "spz_exchange_dedupe_" + System.Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(dir);
			var loaded = new List<Texture2D>();
			try {
				var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
				var px = new Color32[32 * 32];
				for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(i * 37), (byte)(i * 91), (byte)(i * 53), 255);
				tex.SetPixels32(px);
				tex.Apply(false, false);
				byte[] png = tex.EncodeToPNG(); // >256 bytes, >2x2 so it is a real albedo
				Object.DestroyImmediate(tex);
				string pngPath = Path.Combine(dir, "from_blender.png");
				string fbxPath = Path.Combine(dir, "from_blender.fbx");
				File.WriteAllBytes(pngPath, png);
				File.WriteAllBytes(fbxPath, new byte[] { 0x1 }); // path only; never parsed

				var method = typeof(ModelsHandler3D_ImportHelper).GetMethod(
					"TryLoadAllSiblingExchangeAlbedos",
					System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
				Assert.That(method, Is.Not.Null, "sibling scan helper must exist");
				var diffuse = new List<Texture2D>();
				var scanned = new HashSet<Texture>();
				var paths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
				method.Invoke(null, new object[] { pngPath, diffuse, scanned, paths });
				method.Invoke(null, new object[] { fbxPath, diffuse, scanned, paths });
				loaded.AddRange(diffuse);
				Assert.That(diffuse.Count, Is.EqualTo(1),
					"the same file reachable from both scans must load exactly once");
			} finally {
				foreach (var t in loaded) if (t != null) Object.DestroyImmediate(t);
				try { Directory.Delete(dir, true); } catch { }
			}
		}

		[Test]
		public void DetermineUdims_NumbersNamelessFilesLikeNativeMultiImageImport() {
			var a = new Texture2D(4, 4) { name = "from_spz__Cube" };
			var b = new Texture2D(4, 4) { name = "from_spz__Sphere" };
			try {
				var dict = UDIMs_Helper.Determine_UDIMs(new System.Collections.Generic.Dictionary<Texture2D, string> {
					{ a, "from_spz__Cube.png" },
					{ b, "from_spz__Sphere.png" },
				});
				Assert.That(new[] { dict[a].ToInt(), dict[b].ToInt() }, Is.EquivalentTo(new[] { 1001, 1002 }),
					"several UV files without a 1001-style name must land on distinct UDIM tiles, not one shared 0-1 island");
			} finally {
				Object.DestroyImmediate(a);
				Object.DestroyImmediate(b);
			}
		}

		[Test]
		public void ApplyMatchedAlbedos_OverwritesSharedHandshakeSoEachObjectKeepsItsMap() {
			Shader shader = Shader.Find("Standard");
			if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null) Assert.Inconclusive("no lit shader available in this editor");

			var root = new GameObject("root");
			var handshake = new Texture2D(8, 8) { name = "from_spz" };
			var cubeTex = new Texture2D(8, 8) { name = "from_spz__Cube" };
			var sphereTex = new Texture2D(8, 8) { name = "from_spz__Sphere" };
			var matA = new Material(shader);
			var matB = new Material(shader);
			try {
				matA.SetTexture("_MainTex", handshake);
				matB.SetTexture("_MainTex", handshake);
				var a = new GameObject("Cube"); a.transform.SetParent(root.transform);
				var b = new GameObject("Sphere"); b.transform.SetParent(root.transform);
				a.AddComponent<MeshRenderer>().sharedMaterial = matA;
				b.AddComponent<MeshRenderer>().sharedMaterial = matB;

				ModelsHandler3D_ImportHelper.ApplyMatchedAlbedosToImportedRenderers(
					root, new[] { handshake, cubeTex, sphereTex });

				Assert.That(matA.GetTexture("_MainTex"), Is.SameAs(cubeTex),
					"named Cube sidecar must replace the shared handshake on Cube");
				Assert.That(matB.GetTexture("_MainTex"), Is.SameAs(sphereTex),
					"named Sphere sidecar must replace the shared handshake on Sphere");
			} finally {
				Object.DestroyImmediate(root);
				Object.DestroyImmediate(handshake);
				Object.DestroyImmediate(cubeTex);
				Object.DestroyImmediate(sphereTex);
				Object.DestroyImmediate(matA);
				Object.DestroyImmediate(matB);
			}
		}

		[Test]
		public void ApplyMatchedAlbedos_AssignsEachEmptyRendererItsOwnMap() {
			Shader shader = Shader.Find("Standard");
			if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
			if (shader == null) Assert.Inconclusive("no lit shader available in this editor");

			var root = new GameObject("root");
			var cubeTex = new Texture2D(8, 8) { name = "from_spz__Cube" };
			var sphereTex = new Texture2D(8, 8) { name = "from_spz__Sphere" };
			var matA = new Material(shader);
			var matB = new Material(shader);
			try {
				var a = new GameObject("Cube"); a.transform.SetParent(root.transform);
				var b = new GameObject("Sphere"); b.transform.SetParent(root.transform);
				a.AddComponent<MeshRenderer>().sharedMaterial = matA;
				b.AddComponent<MeshRenderer>().sharedMaterial = matB;

				ModelsHandler3D_ImportHelper.ApplyMatchedAlbedosToImportedRenderers(
					root, new[] { cubeTex, sphereTex });

				Assert.That(matA.GetTexture("_MainTex"), Is.SameAs(cubeTex),
					"Cube must receive the Cube sidecar, not Sphere's map");
				Assert.That(matB.GetTexture("_MainTex"), Is.SameAs(sphereTex),
					"Sphere must receive the Sphere sidecar, not Cube's map");
			} finally {
				Object.DestroyImmediate(root);
				Object.DestroyImmediate(cubeTex);
				Object.DestroyImmediate(sphereTex);
				Object.DestroyImmediate(matA);
				Object.DestroyImmediate(matB);
			}
		}

		[Test]
		public void DefaultUvTile_IgnoresFloatBleedPastOne() {
			var mesh = new Mesh();
			try {
				mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
				mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1.002f, 0.5f), new Vector2(0.2f, 1.001f) };
				mesh.triangles = new[] { 0, 1, 2 };
				Assert.That(ModelsHandler3D_ImportHelper.MeshOccupiesOnlyDefaultUvTile(mesh), Is.True,
					"1.00x UV bleed must stay on UDIM 1001 so extra objects can be moved to 1002");
			} finally {
				Object.DestroyImmediate(mesh);
			}
		}

		[Test]
		public void OffsetMeshUv0_ParksOriginOnAssignedTileNotPreviousCeilBoundary() {
			var mesh = new Mesh();
			try {
				mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
				mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.2f, 1f) };
				mesh.triangles = new[] { 0, 1, 2 };
				ModelsHandler3D_ImportHelper.OffsetMeshUv0(mesh, new Vector2(1f, 0f));
				foreach (Vector2 uv in mesh.uv) {
					int x = Mathf.Max(0, Mathf.CeilToInt(uv.x) - 1);
					int y = Mathf.Max(0, Mathf.CeilToInt(uv.y) - 1);
					Assert.That(x, Is.EqualTo(1), "UV " + uv + " must occupy 1002 (Ceil-1), not leftover 1001 at 1.0");
					Assert.That(y, Is.EqualTo(0), "V stays on the 1001–1010 row");
				}
			} finally {
				Object.DestroyImmediate(mesh);
			}
		}

		[Test]
		public void ParkUvOntoTileOrigin_1001IsNoOpAnd1002NudgeMatchesOffsetMeshUv0() {
			Assert.That(ModelsHandler3D_ImportHelper.ParkUvOntoTileOrigin(new Vector2(0.2f, 0.3f), Vector2.zero),
				Is.EqualTo(new Vector2(0.2f, 0.3f)), "1001 origin is identity — that is the working tile");
			Vector2 seam = ModelsHandler3D_ImportHelper.ParkUvOntoTileOrigin(new Vector2(1f, 0.4f), new Vector2(1f, 0f));
			Assert.That(seam.x, Is.EqualTo(1.0001f).Within(1e-6f),
				"1002 must use the same origin-park OffsetMeshUv0 uses after the add");
			Assert.That(seam.y, Is.EqualTo(0.4f).Within(1e-6f));
			Vector2 interior = ModelsHandler3D_ImportHelper.ParkUvOntoTileOrigin(new Vector2(1.35f, 0.2f), new Vector2(1f, 0f));
			Assert.That(interior.x, Is.EqualTo(1.35f).Within(1e-6f));
		}

		[Test]
		public void ParkNativeIslands_SeamAtU1MovesOnto1002WithoutAddingAnotherTile() {
			var mesh = new Mesh();
			try {
				mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
				mesh.uv = new[] { new Vector2(1f, 0.2f), new Vector2(1.8f, 0.2f), new Vector2(1.4f, 0.9f) };
				mesh.triangles = new[] { 0, 1, 2 };
				ModelsHandler3D_ImportHelper.ParkNativeIslandsOntoOccupiedTiles(mesh);
				Assert.That(mesh.uv[0].x, Is.EqualTo(1.0001f).Within(1e-6f),
					"native 1002 seam at U=1 must park onto 1002, not stay on 1001");
				Assert.That(mesh.uv[1].x, Is.EqualTo(1.8f).Within(1e-6f),
					"do not add another +1 — that would slide the island onto 1003");
			} finally {
				Object.DestroyImmediate(mesh);
			}
		}

		[Test]
		public void Layout_ThreeDefaultSubmeshesUnderOneObject_EachGetsOwnTileOffset() {
			var root = new GameObject("from_spz");
			var obj = new GameObject("Body");
			SD_3D_Mesh[] sms = new SD_3D_Mesh[3];
			try {
				obj.transform.SetParent(root.transform, false);
				for (int i = 0; i < 3; i++) {
					var go = new GameObject("island_" + i);
					go.transform.SetParent(obj.transform, false);
					var mesh = new Mesh { name = "island_" + i };
					mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
					mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(0.2f, 1f) };
					mesh.triangles = new[] { 0, 1, 2 };
					go.AddComponent<MeshFilter>().sharedMesh = mesh;
					go.AddComponent<MeshRenderer>();
					sms[i] = go.AddComponent<SD_3D_Mesh>();
					sms[i].ReplaceSharedMesh(mesh);
				}
				ModelsHandler3D_ImportHelper.LayoutEachImportObjectOntoOwnUdimTiles(sms, root.transform);
				Assert.That(sms[0].exchangeUvTileOffset, Is.EqualTo(Vector2.zero),
					"1001 keeps identity offset");
				Assert.That(sms[1].exchangeUvTileOffset, Is.EqualTo(new Vector2(1f, 0f)),
					"second 0–1 submesh must run OffsetMeshUv0 onto 1002 even under one Blender object");
				Assert.That(sms[2].exchangeUvTileOffset, Is.EqualTo(new Vector2(2f, 0f)),
					"third 0–1 submesh must run OffsetMeshUv0 onto 1003");
				foreach (Vector2 uv in sms[1]._sharedMesh.uv) {
					int x = Mathf.Max(0, Mathf.CeilToInt(uv.x) - 1);
					Assert.That(x, Is.EqualTo(1), "1002 island UV " + uv);
				}
				foreach (Vector2 uv in sms[2]._sharedMesh.uv) {
					int x = Mathf.Max(0, Mathf.CeilToInt(uv.x) - 1);
					Assert.That(x, Is.EqualTo(2), "1003 island UV " + uv);
				}
			} finally {
				Object.DestroyImmediate(root);
			}
		}

		[Test]
		public void Layout_MixedMesh_DefaultIslandsMoveToFreeTile_NativeIslandsUntouched() {
			var root = new GameObject("from_spz");
			var obj = new GameObject("Body");
			SD_3D_Mesh sm;
			try {
				obj.transform.SetParent(root.transform, false);
				var go = new GameObject("mixed");
				go.transform.SetParent(obj.transform, false);
				var mesh = new Mesh { name = "mixed" };
				// Triangle 0: island on tile 0 (0–1). Triangle 1: native island already on 1002 (x∈[1,2]).
				mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.zero, Vector3.right, Vector3.up };
				mesh.uv = new[] {
					new Vector2(0.2f, 0.2f), new Vector2(0.4f, 0.4f), new Vector2(0.3f, 0.5f),
					new Vector2(1.3f, 0.3f), new Vector2(1.5f, 0.6f), new Vector2(1.4f, 0.8f)
				};
				mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				go.AddComponent<MeshRenderer>();
				sm = go.AddComponent<SD_3D_Mesh>();
				sm.ReplaceSharedMesh(mesh);

				ModelsHandler3D_ImportHelper.LayoutEachImportObjectOntoOwnUdimTiles(new[] { sm }, root.transform);

				Assert.That(sm.exchangeUvTileOffset, Is.EqualTo(new Vector2(2f, 0f)),
					"mixed mesh's 0–1 part must get a free tile (1003), not stay on 1001 or collide with native 1002");
				var uvs = sm._sharedMesh.uv;
				for (int i = 0; i < 3; i++) {
					Assert.That(UvToUdimAxisForTest(uvs[i].x), Is.EqualTo(2), "tile-0 island UV " + uvs[i] + " must move to 1003");
				}
				Assert.That(uvs[3], Is.EqualTo(new Vector2(1.3f, 0.3f)), "native 1002 island must not be re-offset");
				Assert.That(uvs[4], Is.EqualTo(new Vector2(1.5f, 0.6f)), "native 1002 island must not be re-offset");
				Assert.That(uvs[5], Is.EqualTo(new Vector2(1.4f, 0.8f)), "native 1002 island must not be re-offset");
			} finally {
				Object.DestroyImmediate(root);
			}
		}

		static int UvToUdimAxisForTest(float t) => Mathf.Max(0, Mathf.CeilToInt(t) - 1);

		[Test]
		public void ParkNative_DoesNotPullUvFromPreviousTileAcrossSeam() {
			var mesh = new Mesh { name = "native_1002" };
			mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
			mesh.uv = new[] { new Vector2(0.97f, 0.5f), new Vector2(1.5f, 0.5f), new Vector2(1.2f, 0.8f) };
			mesh.triangles = new[] { 0, 1, 2 };
			try {
				ModelsHandler3D_ImportHelper.ParkNativeIslandsOntoOccupiedTiles(mesh);
				Assert.That(mesh.uv[0].x, Is.EqualTo(0.97f).Within(1e-6f),
					"UV on tile 1001 side at x=0.97 must not be moved onto the 1002 seam");
				Assert.That(mesh.uv[1].x, Is.EqualTo(1.5f).Within(1e-6f), "native UV must not be shifted");
			} finally {
				Object.DestroyImmediate(mesh);
			}
		}

		[Test]
		public void NativeIsland_WithSliverPast1001Edge_IsNotReTiledOrShifted() {
			var root = new GameObject("from_spz");
			var obj = new GameObject("Body");
			SD_3D_Mesh sm;
			try {
				obj.transform.SetParent(root.transform, false);
				var go = new GameObject("native");
				go.transform.SetParent(obj.transform, false);
				var mesh = new Mesh { name = "native" };
				mesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.up };
				// Native 1002 island; one vertex sits a hair past x=1.0 (1.02), which must not count as tile 0.
				mesh.uv = new[] { new Vector2(1.02f, 0.3f), new Vector2(1.5f, 0.6f), new Vector2(1.4f, 0.8f) };
				mesh.triangles = new[] { 0, 1, 2 };
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				go.AddComponent<MeshRenderer>();
				sm = go.AddComponent<SD_3D_Mesh>();
				sm.ReplaceSharedMesh(mesh);

				ModelsHandler3D_ImportHelper.LayoutEachImportObjectOntoOwnUdimTiles(new[] { sm }, root.transform);

				Assert.That(sm.exchangeUvTileOffset, Is.EqualTo(Vector2.zero),
					"native 1002 island must not be re-tiled or offset by a sliver");
				Assert.That(sm._sharedMesh.uv[0].x, Is.EqualTo(1.02f).Within(1e-6f),
					"sliver UV must stay on 1002 (not move to 1003)");
				Assert.That(sm._sharedMesh.uv[1].x, Is.EqualTo(1.5f).Within(1e-6f));
			} finally {
				Object.DestroyImmediate(root);
			}
		}

		[Test]
		public void AssignMariTiles_TwoDefaultIslandsGet1001And1002() {
			var a = new System.Collections.Generic.HashSet<int> { 1001 };
			var b = new System.Collections.Generic.HashSet<int> { 1001 };
			int[] tiles = ModelsHandler3D_ImportHelper.AssignMariTilesForObjectOccupancy(
				new[] { a, b }, UDIMs_Helper.MAX_NUM_UDIMS);
			Assert.That(tiles, Is.EqualTo(new[] { 1001, 1002 }),
				"one Blender multi-select import must park each 0–1 object on its own Mari tile");
		}

		[Test]
		public void AssignMariTiles_NativeRangeKeepsTilesAndNextObjectStartsAfter() {
			var native = new System.Collections.Generic.HashSet<int> { 1001, 1002 };
			var extra = new System.Collections.Generic.HashSet<int> { 1001 };
			int[] tiles = ModelsHandler3D_ImportHelper.AssignMariTilesForObjectOccupancy(
				new[] { native, extra }, UDIMs_Helper.MAX_NUM_UDIMS);
			Assert.That(tiles, Is.EqualTo(new[] { 1001, 1003 }),
				"an object that already spans 1001–1002 must not share those tiles with the next object");
		}

		[Test]
		public void NextFreeMariUdim_SkipsUsedTiles() {
			var used = new System.Collections.Generic.HashSet<int> { 1001, 1002 };
			Assert.That(ModelsHandler3D_ImportHelper.NextFreeMariUdim(used, 1001, 24), Is.EqualTo(1003));
		}

		[Test]
		public void TryExtractUdimFromName_KeepsDotTileTailOfLoadedTextureName() {
			Assert.That(UDIMs_Helper.TryExtract_UDIM_fromName("body.1002", out UDIM_Sector dot), Is.True,
				"a loaded Texture2D named 'body.1002' must still parse — stripping an 'extension' would eat the tile tag");
			Assert.That(dot.ToInt(), Is.EqualTo(1002));
			Assert.That(UDIMs_Helper.TryExtract_UDIM_fromName("body_1003", out UDIM_Sector und), Is.True);
			Assert.That(und.ToInt(), Is.EqualTo(1003));
			Assert.That(UDIMs_Helper.TryExtract_UDIM_fromName("from_spz__Cube", out _), Is.False);
		}

		[Test]
		public void BuildTileAlignedSlices_FilenameUdimNumbersClaimTheirOwnTiles() {
			var t1 = new Texture2D(4, 4) { name = "paint.1001" };
			var t3 = new Texture2D(4, 4) { name = "paint.1003" };
			var t2 = new Texture2D(4, 4) { name = "paint.1002" };
			try {
				var known = new List<UDIM_Sector> { new UDIM_Sector(1001), new UDIM_Sector(1002), new UDIM_Sector(1003) };
				// Deliberately scrambled scan order: .fbm / sibling folder enumeration must not decide tiles.
				ModelsHandler3D_ImportHelper.BuildTileAlignedAlbedoSlices(
					known, null, new List<Texture2D> { t3, t1, t2 }, null,
					out List<Texture2D> textures, out List<UDIM_Sector> udims);
				Assert.That(textures, Is.EqualTo(new[] { t1, t2, t3 }),
					"each numbered UDIM map must land on its own tile — first island right, later islands shifted was the bug");
				Assert.That(udims.Count, Is.EqualTo(3));
				for (int i = 0; i < 3; i++)
					Assert.That(udims[i].ToInt(), Is.EqualTo(1001 + i), "slice order must match _allKnownUdims for the positional blit");
			} finally {
				Object.DestroyImmediate(t1);
				Object.DestroyImmediate(t2);
				Object.DestroyImmediate(t3);
			}
		}

		[Test]
		public void BuildTileAlignedSlices_UntexturedKnownTileIsPaddedNotShifted() {
			var a = new Texture2D(4, 4) { name = "Cube" };
			var b = new Texture2D(4, 4) { name = "Sphere" };
			Texture2D blank = null;
			try {
				var known = new List<UDIM_Sector> { new UDIM_Sector(1001), new UDIM_Sector(1002), new UDIM_Sector(1003) };
				var claims = new List<KeyValuePair<int, Texture2D>> {
					new KeyValuePair<int, Texture2D>(1001, a),
					new KeyValuePair<int, Texture2D>(1003, b),
				};
				ModelsHandler3D_ImportHelper.BuildTileAlignedAlbedoSlices(
					known, claims, null,
					exemplar => blank = new Texture2D(exemplar.width, exemplar.height),
					out List<Texture2D> textures, out List<UDIM_Sector> udims);
				Assert.That(textures.Count, Is.EqualTo(3),
					"slice count must equal known tile count — a compacted list shifts every later map one tile over");
				Assert.That(textures[0], Is.SameAs(a));
				Assert.That(textures[1], Is.SameAs(blank), "the gap tile gets the transparent placeholder, not Sphere's map");
				Assert.That(textures[2], Is.SameAs(b), "Sphere's map must stay on 1003, not slide onto 1002");
				Assert.That(udims.Count, Is.EqualTo(3));
			} finally {
				Object.DestroyImmediate(a);
				Object.DestroyImmediate(b);
				if (blank != null) Object.DestroyImmediate(blank);
			}
		}

		[Test]
		public void BuildTileAlignedSlices_ResolutionStampNameDoesNotClaimTile() {
			var a = new Texture2D(4, 4) { name = "albedo_1024x1024" };
			Texture2D blank = null;
			try {
				var known = new List<UDIM_Sector> { new UDIM_Sector(1001), new UDIM_Sector(1002) };
				ModelsHandler3D_ImportHelper.BuildTileAlignedAlbedoSlices(
					known, null, new List<Texture2D> { a },
					exemplar => blank = new Texture2D(exemplar.width, exemplar.height),
					out List<Texture2D> textures, out List<UDIM_Sector> udims);
				Assert.That(textures.Count, Is.EqualTo(2));
				Assert.That(textures[0], Is.SameAs(a),
					"'1024' is not a tile the mesh occupies — the map falls back to leftover order on 1001");
				Assert.That(textures[1], Is.SameAs(blank));
			} finally {
				Object.DestroyImmediate(a);
				if (blank != null) Object.DestroyImmediate(blank);
			}
		}

		[Test]
		public void BuildTileAlignedSlices_SingleKnownTileKeepsNullUdims() {
			var a = new Texture2D(4, 4) { name = "from_spz" };
			try {
				var known = new List<UDIM_Sector> { new UDIM_Sector(1001) };
				ModelsHandler3D_ImportHelper.BuildTileAlignedAlbedoSlices(
					known, null, new List<Texture2D> { a }, null,
					out List<Texture2D> textures, out List<UDIM_Sector> udims);
				Assert.That(textures, Is.EqualTo(new[] { a }));
				Assert.That(udims, Is.Null, "single-tile imports keep the legacy no-UDIM form");
			} finally {
				Object.DestroyImmediate(a);
			}
		}

		[Test]
		public void ImportObjectRoot_UsesAssimpObjectNodeNotFbxDummy() {
			var fileRoot = new GameObject("from_spz.fbx");
			var dummy = new GameObject("RootNode");
			var cube = new GameObject("Cube");
			var sphere = new GameObject("Sphere");
			var cubeMesh = new GameObject("CubeMesh");
			var sphereMesh = new GameObject("SphereMesh");
			try {
				dummy.transform.SetParent(fileRoot.transform, false);
				cube.transform.SetParent(dummy.transform, false);
				sphere.transform.SetParent(dummy.transform, false);
				cubeMesh.transform.SetParent(cube.transform, false);
				sphereMesh.transform.SetParent(sphere.transform, false);

				Transform cubeObj = ModelsHandler3D_ImportHelper.ImportObjectRoot(
					cubeMesh.transform, fileRoot.transform);
				Transform sphereObj = ModelsHandler3D_ImportHelper.ImportObjectRoot(
					sphereMesh.transform, fileRoot.transform);

				Assert.That(cubeObj, Is.SameAs(cube.transform),
					"FBX dummy RootNode must not merge Cube and Sphere into one UDIM group");
				Assert.That(sphereObj, Is.SameAs(sphere.transform));
				Assert.That(cubeObj, Is.Not.SameAs(sphereObj));
			} finally {
				Object.DestroyImmediate(fileRoot);
			}
		}

		[Test]
		public void ImportPipeline_RoutesNodeTransformsThroughFallbackAndKeepsMaterialTextures() {
			string root = Directory.GetCurrentDirectory();
			string loader = File.ReadAllText(Path.Combine(root, "Assets", "_gm", "Features", "3D Models", "AssimpLoader.cs"));
			string helper = File.ReadAllText(Path.Combine(root, "Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs"));

			Assert.That(loader, Does.Contain("ApplyNodeTransform(nodeObject.transform, sysMat)"),
				"every node transform must go through the fallback-aware apply");
			Assert.That(loader, Does.Contain("DecomposeNodeMatrixManual"),
				"a Decompose failure must still extract TRS instead of dropping the node");
			Assert.That(helper, Does.Contain("MaterialHasUsableAlbedo"),
				"the import albedo fallback must not clobber materials that already have a real texture");
			Assert.That(helper, Does.Contain("TryLoadAllSiblingExchangeAlbedos(_path_recentlyImported"),
				"FBX folder maps must load even when Assimp already bound one handshake image");
			Assert.That(helper, Does.Contain("ApplyMatchedAlbedosToImportedRenderers"),
				"multi-select import must match albedos per renderer instead of stamping the first map");
			Assert.That(helper, Does.Contain("LayoutEachImportObjectOntoOwnUdimTiles"),
				"GO multi-object import must assign each object its own UDIM range before the UV0 scan");
			Assert.That(helper, Does.Not.Contain("if (groups.Count <= 1) return"),
				"a single Blender object with several 0–1 submeshes must still offset 1002+");
			Assert.That(helper, Does.Contain("ParkNativeIslandsOntoOccupiedTiles"),
				"native 1002+ islands must get the same origin-park as OffsetMeshUv0, without adding another tile");
			Assert.That(helper, Does.Contain("AssignMariTilesForObjectOccupancy"),
				"tile allocation must be programmatic Mari numbering, not a shared 0–1 island");
			Assert.That(helper, Does.Contain("MariTileForImportedMesh"),
				"UV-gen images must follow each object's occupied tile, not a single fallback slice");
			Assert.That(helper, Does.Contain("MatchAlbedoForRenderer(sm._meshRenderer, fallback)"),
				"sidecars present beside the FBX must bind even when Assimp left the material empty");
			int build = helper.IndexOf("void BuildGenDataAlbedosFromMeshes(", System.StringComparison.Ordinal);
			Assert.That(build, Is.GreaterThan(0));
			string buildBody = helper.Substring(build, System.Math.Min(1800, helper.Length - build));
			int named = buildBody.IndexOf("MatchAlbedoForRenderer(sm._meshRenderer, fallback)", System.StringComparison.Ordinal);
			int mat = buildBody.IndexOf("AlbedoTexture2D(sm._meshRenderer)", System.StringComparison.Ordinal);
			Assert.That(named, Is.GreaterThan(0));
			Assert.That(mat, Is.GreaterThan(named),
				"do not let a shared handshake on the material hide per-object sidecar maps");
			Assert.That(loader, Does.Contain("Key by index, not name"),
				"duplicate Blender material names must not share one Assimp material");
		}

		[Test]
		public void BlenderTwoObjectFbx_RelativePoseMatchesGThenLeftHanded() {
			AssertImportedTwoCubePose("blender_two_object_axis.fbx", applyExportAxisBasis: false);
		}

		[Test]
		public void BlenderTwoObjectFbx_MeshWorldCentersMatchNodePose() {
			AssertImportedTwoCubePose("blender_two_object_axis.fbx", applyExportAxisBasis: false,
				alsoCheckMeshBounds: true);
		}

		[Test]
		public void BlenderTwoObjectFbx_GoDefaultAxisBasisStillKeepsRelativePose() {
			int order = PlayerPrefs.GetInt(ExportAxisSettings.AxisOrderPrefKey, 0);
			int fx = PlayerPrefs.GetInt(ExportAxisSettings.FlipXPrefKey, 0);
			int fy = PlayerPrefs.GetInt(ExportAxisSettings.FlipYPrefKey, 0);
			int fz = PlayerPrefs.GetInt(ExportAxisSettings.FlipZPrefKey, 0);
			PlayerPrefs.DeleteKey(ExportAxisSettings.AxisOrderPrefKey);
			PlayerPrefs.DeleteKey(ExportAxisSettings.FlipXPrefKey);
			PlayerPrefs.DeleteKey(ExportAxisSettings.FlipYPrefKey);
			PlayerPrefs.DeleteKey(ExportAxisSettings.FlipZPrefKey);
			PlayerPrefs.Save();
			try {
				AssertImportedTwoCubePose("blender_two_object_axis.fbx", applyExportAxisBasis: true,
					alsoCheckMeshBounds: true);
			} finally {
				PlayerPrefs.SetInt(ExportAxisSettings.AxisOrderPrefKey, order);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipXPrefKey, fx);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipYPrefKey, fy);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipZPrefKey, fz);
				PlayerPrefs.Save();
			}
		}

		[Test]
		public void BlenderTwoObjectFbx_MeshOnlyExport_RelativePose() {
			AssertImportedTwoCubePose("blender_two_object_axis_mesh_only.fbx", applyExportAxisBasis: false,
				alsoCheckMeshBounds: true);
		}

		[Test]
		public void BlenderTwoObjectFbx_IgnoresNonDefaultGoAxisWhenOptedOut() {
			// GO Blender import must pass applyExportAxisBasis:false so migrated XZY/ZYX prefs
			// cannot remap a file Blender already wrote as Y-up/−Z.
			int order = PlayerPrefs.GetInt(ExportAxisSettings.AxisOrderPrefKey, 0);
			int fx = PlayerPrefs.GetInt(ExportAxisSettings.FlipXPrefKey, 0);
			int fy = PlayerPrefs.GetInt(ExportAxisSettings.FlipYPrefKey, 0);
			int fz = PlayerPrefs.GetInt(ExportAxisSettings.FlipZPrefKey, 0);
			ExportAxisSettings.Order = ExportAxisSettings.AxisOrder.XZY;
			PlayerPrefs.Save();
			try {
				AssertImportedTwoCubePose("blender_two_object_axis.fbx", applyExportAxisBasis: false,
					alsoCheckMeshBounds: true);
			} finally {
				PlayerPrefs.SetInt(ExportAxisSettings.AxisOrderPrefKey, order);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipXPrefKey, fx);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipYPrefKey, fy);
				PlayerPrefs.SetInt(ExportAxisSettings.FlipZPrefKey, fz);
				PlayerPrefs.Save();
			}
		}

		static void AssertImportedTwoCubePose(string fileName, bool applyExportAxisBasis,
			bool alsoCheckMeshBounds = false) {
			string path = Path.Combine(Directory.GetCurrentDirectory(), "scripts", "fixtures", fileName);
			if (!File.Exists(path))
				Assert.Inconclusive("run scripts/write_two_cube_fbx_fixture.py in Blender first");

			var loaded = new AssimpLoader().Load(path, applyExportAxisBasis);
			Assert.That(loaded, Is.Not.Null, "Assimp must load " + fileName);
			try {
				Transform a = FindNamed(loaded.transform, "A");
				Transform b = FindNamed(loaded.transform, "B");
				Assert.That(a, Is.Not.Null, "missing A in " + DumpHierarchy(loaded.transform));
				Assert.That(b, Is.Not.Null, "missing B in " + DumpHierarchy(loaded.transform));
				Vector3 aO = a.position;
				Vector3 bO = b.position;
				Vector3 bX = b.TransformPoint(Vector3.right);
				Vector3 rel = bO - aO;
				float dist = rel.magnitude;
				Assert.That(dist, Is.GreaterThan(1e-3f),
					"A and B must not collapse onto each other. " + DumpHierarchy(loaded.transform));
				Vector3 relN = rel / dist;
				AssertVec(relN, Vector3.right, 0.05f, "B-A after import must lie on Unity +X");
				float scale = dist / 2f;
				AssertVec((bX - bO) / scale, Vector3.forward, 0.15f,
					"B local +X is Unity +Z after the Blender Z-up map");
				if (!alsoCheckMeshBounds) return;
				Vector3 aMesh = WorldMeshCenter(a);
				Vector3 bMesh = WorldMeshCenter(b);
				Vector3 meshRel = bMesh - aMesh;
				float meshDist = meshRel.magnitude;
				Assert.That(meshDist, Is.GreaterThan(1e-3f), "mesh bounds of A and B collapsed");
				AssertVec(meshRel / meshDist, Vector3.right, 0.08f,
					"mesh world centers must keep B-A on +X, not node TRS while verts sit elsewhere");
				float nodeToMesh = Vector3.Distance(aO, aMesh) / dist;
				Assert.That(nodeToMesh, Is.LessThan(0.25f),
					"A mesh center drifted from node origin (double-applied TRS). node="
					+ aO + " mesh=" + aMesh + " hierarchy=" + DumpHierarchy(loaded.transform));
			} finally {
				Object.DestroyImmediate(loaded);
			}
		}

		static Vector3 WorldMeshCenter(Transform obj) {
			var filters = obj.GetComponentsInChildren<MeshFilter>();
			Assert.That(filters.Length, Is.GreaterThan(0), "no MeshFilter under " + obj.name);
			Vector3 acc = Vector3.zero;
			int n = 0;
			for (int i = 0; i < filters.Length; i++) {
				if (filters[i].sharedMesh == null) continue;
				acc += filters[i].transform.TransformPoint(filters[i].sharedMesh.bounds.center);
				n++;
			}
			Assert.That(n, Is.GreaterThan(0), "no mesh data under " + obj.name);
			return acc / n;
		}

		static string DumpHierarchy(Transform t, int depth = 0) {
			var mf = t.GetComponent<MeshFilter>();
			string extra = "";
			if (mf != null && mf.sharedMesh != null) {
				Bounds lb = mf.sharedMesh.bounds;
				extra = " meshLocalCenter=" + lb.center + " verts=" + mf.sharedMesh.vertexCount;
			}
			string line = new string(' ', depth * 2) + t.name
				+ " pos=" + t.localPosition + " rot=" + t.localEulerAngles + extra + " | ";
			for (int i = 0; i < t.childCount; i++)
				line += DumpHierarchy(t.GetChild(i), depth + 1);
			return line;
		}

		static Transform FindNamed(Transform t, string name) {
			if (t.name == name) return t;
			for (int i = 0; i < t.childCount; i++) {
				Transform f = FindNamed(t.GetChild(i), name);
				if (f != null) return f;
			}
			return null;
		}
	}
}
