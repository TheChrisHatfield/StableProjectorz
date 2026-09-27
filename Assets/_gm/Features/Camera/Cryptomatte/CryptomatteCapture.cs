using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Armed by the CryptomatteSPZ add-on. Draws one hard id matte per contrast
	/// pass, after that pass has blitted depth. Idle frames do nothing.
	/// Spec: docs/specs/spz-cryptomatte/spec.md
	/// </summary>
	public static class CryptomatteCapture {

		public struct CameraNote {
			public int viewCameraIndex;
			public int width;
			public int height;
			public int meshCount;
			public string[] manifestKeys;
			public string[] materialKeys;
			public string[] assetKeys;
		}

		public const int MaxCameras = 6;

		static bool _arm;
		static bool _loopOpen;
		static Material _mat;
		static readonly List<CameraNote> _notes = new List<CameraNote>();
		static readonly List<RenderTexture> _mattes = new List<RenderTexture>();
		static string _lastError;

		public static bool IsArmed => _arm;
		public static IReadOnlyList<CameraNote> Notes => _notes;
		public static string LastError => _lastError;

		public static void Arm() {
			_arm = true;
			_lastError = null;
		}

		static bool _replacedThisLoop;

		public static void BeginDepthLoop() {
			if (!_arm) return;
			_loopOpen = true;
			_replacedThisLoop = false;
			_lastError = null;
			Discard();
		}

		public static void EndDepthLoop() {
			if (!_loopOpen) return;
			_loopOpen = false;
			_arm = false;
			if (!_replacedThisLoop && string.IsNullOrEmpty(_lastError))
				_lastError = "Depth cameras did not draw a cryptomatte";
		}

		public static void Discard() {
			ReleaseMattes();
			_notes.Clear();
		}

		public static void AbortArm() {
			_arm = false;
			_loopOpen = false;
			Discard();
		}

		public static void DrawContrastMatte(Camera depthCamera, int viewCameraIndex, int width, int height) {
			if (!_loopOpen || depthCamera == null || width <= 0 || height <= 0) return;
			if (_replacedThisLoop && _mattes.Count >= MaxCameras) return;
			Material mat = Mat();
			if (mat == null) {
				_lastError = "CryptomatteId shader missing";
				return;
			}

			var matte = new RenderTexture(width, height, 32, RenderTextureFormat.ARGBFloat) {
				name = "Cryptomatte_" + viewCameraIndex,
				hideFlags = HideFlags.HideAndDontSave,
				antiAliasing = 1,
				filterMode = FilterMode.Point,
				useMipMap = false,
			};
			if (!matte.Create() || !matte.IsCreated()) {
				_lastError = "Cryptomatte render target failed";
				UnityEngine.Object.DestroyImmediate(matte);
				return;
			}
			if (!_replacedThisLoop) {
				_notes.Clear();
				ReleaseMattes();
				_replacedThisLoop = true;
			}
			RenderTexture prev = RenderTexture.active;
			var prevTarget = depthCamera.targetTexture;
			bool prevHdr = depthCamera.allowHDR;
			Camera prevCurrent = Camera.current;
			bool prevSrgb = GL.sRGBWrite;
			var keys = new List<string>();
			var materialKeys = new List<string>();
			var assetKeys = new List<string>();
			bool pushed = false;
			bool stored = false;
			try {
				depthCamera.allowHDR = true;
				depthCamera.targetTexture = matte;
				depthCamera.cullingMatrix = Matrix4x4.Ortho(-100000f, 100000f, -100000f, 100000f, -100000f, 100000f);
				CameraTools.ShiftViewportCenter_ofProjMat(depthCamera, ProjectionCenter(viewCameraIndex));
				RenderTexture.active = matte;
				GL.sRGBWrite = false;
				GL.Clear(true, true, Color.clear);
				GL.PushMatrix();
				pushed = true;
				Camera.SetupCurrent(depthCamera);
				GL.LoadProjectionMatrix(depthCamera.projectionMatrix);
				GL.modelview = depthCamera.worldToCameraMatrix;
				int mask = depthCamera.cullingMask;
				DrawRenderers(mat, mask, viewCameraIndex, keys, materialKeys, assetKeys, UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
				DrawRenderers(mat, mask, viewCameraIndex, keys, materialKeys, assetKeys, UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None));
				_mattes.Add(matte);
				_notes.Add(new CameraNote {
					viewCameraIndex = viewCameraIndex,
					width = width,
					height = height,
					meshCount = keys.Count,
					manifestKeys = keys.ToArray(),
					materialKeys = materialKeys.ToArray(),
					assetKeys = assetKeys.ToArray(),
				});
				stored = true;
			} catch (Exception ex) {
				_lastError = ex.Message;
				if (_mattes.Count > 0 && _mattes[_mattes.Count - 1] == matte)
					_mattes.RemoveAt(_mattes.Count - 1);
			} finally {
				if (pushed) GL.PopMatrix();
				Camera.SetupCurrent(prevCurrent);
				GL.sRGBWrite = prevSrgb;
				depthCamera.ResetCullingMatrix();
				depthCamera.ResetProjectionMatrix();
				depthCamera.allowHDR = prevHdr;
				depthCamera.targetTexture = prevTarget;
				RenderTexture.active = prev;
			}
			if (!stored) {
				matte.Release();
				UnityEngine.Object.DestroyImmediate(matte);
			}
		}

		static string _lastPreviewPath;
		public static string LastPreviewPath => _lastPreviewPath;

		public static string WritePreviewPng(string directory) {
			if (_mattes.Count == 0 || _notes.Count == 0)
				throw new InvalidOperationException("No cryptomatte capture to preview");
			Directory.CreateDirectory(directory);
			CameraNote note = _notes[0];
			byte[] raw = ReadMatteBytes(_mattes[0], note.width, note.height);
			int srcW = note.width;
			int srcH = note.height;
			int stride = PixelStride(raw, srcW, srcH);
			int dstW = Mathf.Min(512, srcW);
			int dstH = Mathf.Max(1, srcH * dstW / srcW);
			var preview = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
			var colors = new Color32[dstW * dstH];
			for (int y = 0; y < dstH; y++) {
				int srcY = srcH - 1 - (y * srcH / dstH);
				for (int x = 0; x < dstW; x++) {
					int srcX = x * srcW / dstW;
					int o = (srcY * srcW + srcX) * stride;
					uint bits = BitConverter.ToUInt32(raw, o);
					float cov = BitConverter.ToSingle(raw, o + 12);
					byte r = (byte)(bits & 255u);
					byte g = (byte)((bits >> 8) & 255u);
					byte b = (byte)((bits >> 16) & 255u);
					if (cov <= 0f) { r = 0; g = 0; b = 0; }
					colors[y * dstW + x] = new Color32(r, g, b, 255);
				}
			}
			preview.SetPixels32(colors);
			preview.Apply(false, false);
			string path = Path.Combine(directory, "cryptomatte_preview.png");
			File.WriteAllBytes(path, preview.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(preview);
			_lastPreviewPath = path;
			return path;
		}

		public static string[] WriteExrs(string directory) {
			if (_mattes.Count == 0) throw new InvalidOperationException("No cryptomatte capture to write");
			if (_notes.Count != _mattes.Count) throw new InvalidOperationException("cryptomatte capture notes do not match the mattes");
			for (int i = 0; i < _notes.Count; i++) {
				if (_notes[i].meshCount <= 0)
					throw new InvalidOperationException("camera " + _notes[i].viewCameraIndex + " captured no meshes");
			}
			Directory.CreateDirectory(directory);
			var paths = new string[_mattes.Count];
			for (int i = 0; i < _mattes.Count; i++) {
				CameraNote note = _notes[i];
				byte[] raw = ReadMatteBytes(_mattes[i], note.width, note.height);
				int count = note.width * note.height;
				int stride = PixelStride(raw, note.width, note.height);
				var id = new float[count];
				var matId = new float[count];
				var assetId = new float[count];
				var cov = new float[count];
				for (int p = 0; p < count; p++) {
					int o = p * stride;
					id[p] = BitConverter.ToSingle(raw, o);
					matId[p] = BitConverter.ToSingle(raw, o + 4);
					assetId[p] = BitConverter.ToSingle(raw, o + 8);
					cov[p] = BitConverter.ToSingle(raw, o + 12);
				}
				string file = Path.Combine(directory, "cryptomatte_cam" + note.viewCameraIndex.ToString() + ".exr");
				CryptomatteExrWriter.WriteObjectMatte(file, note.width, note.height, id, cov, note.manifestKeys, matId, assetId, note.materialKeys, note.assetKeys);
				paths[i] = file;
			}
			return paths;
		}

		static int PixelStride(byte[] raw, int width, int height) {
			int count = width * height;
			int stride = raw.Length / count;
			if (stride < 16)
				throw new InvalidOperationException("cryptomatte readback was not float RGBA");
			return stride;
		}

		static void DrawRenderers(Material mat, int mask, int viewCameraIndex, List<string> keys, List<string> materialKeys, List<string> assetKeys, Renderer[] renderers) {
			if (renderers == null) return;
			int? cam = viewCameraIndex < 0 ? (int?)null : viewCameraIndex;
			for (int i = 0; i < renderers.Length; i++) {
				Renderer renderer = renderers[i];
				if (renderer == null) continue;
				if ((mask & (1 << renderer.gameObject.layer)) == 0) continue;
				if (renderer.GetComponentInParent<Canvas>() != null) continue;
				bool visible = renderer.enabled && renderer.gameObject.activeInHierarchy;
				Mesh mesh = null;
				Matrix4x4 matrix = renderer.localToWorldMatrix;
				bool baked = false;
				if (visible) {
					if (!TryMesh(renderer, out mesh, out matrix)) continue;
					baked = renderer is SkinnedMeshRenderer;
				}
				string meshName = MeshName(renderer, mesh);
				if (string.IsNullOrEmpty(meshName)) {
					if (baked) UnityEngine.Object.DestroyImmediate(mesh);
					continue;
				}
				string key = UniqueObjectKey(keys, meshName, cam, renderer);
				string materialKey = CryptomatteHash.ManifestKey(MaterialName(renderer), cam);
				string assetKey = CryptomatteHash.ManifestKey(AssetName(renderer), cam);
				if (!visible) {
					if (!keys.Contains(key)) keys.Add(key);
					if (!materialKeys.Contains(materialKey)) materialKeys.Add(materialKey);
					if (!assetKeys.Contains(assetKey)) assetKeys.Add(assetKey);
					continue;
				}
				mat.SetFloat("_CryptoId", CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits(key)));
				mat.SetFloat("_CryptoMat", CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits(materialKey)));
				mat.SetFloat("_CryptoAsset", CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits(assetKey)));
				bool drew = false;
				try {
					if (mat.SetPass(0)) {
						for (int s = 0; s < mesh.subMeshCount; s++)
							Graphics.DrawMeshNow(mesh, matrix, s);
						drew = true;
					}
				} finally {
					if (baked) UnityEngine.Object.DestroyImmediate(mesh);
				}
				if (!drew) continue;
				if (!keys.Contains(key)) keys.Add(key);
				if (!materialKeys.Contains(materialKey)) materialKeys.Add(materialKey);
				if (!assetKeys.Contains(assetKey)) assetKeys.Add(assetKey);
			}
		}

		static string UniqueObjectKey(List<string> keys, string meshName, int? cam, Renderer renderer) {
			string key = CryptomatteHash.ManifestKey(meshName, cam);
			if (!keys.Contains(key)) return key;
			return CryptomatteHash.ManifestKey(meshName + "_" + renderer.GetInstanceID().ToString(), cam);
		}

		static byte[] ReadMatteBytes(RenderTexture matte, int width, int height) {
			var tex = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
			RenderTexture prev = RenderTexture.active;
			RenderTexture.active = matte;
			tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
			tex.Apply(false, false);
			RenderTexture.active = prev;
			byte[] raw = tex.GetRawTextureData();
			UnityEngine.Object.DestroyImmediate(tex);
			if (raw == null || raw.Length < width * height * 16)
				throw new InvalidOperationException("cryptomatte readback was not float RGBA");
			return raw;
		}

		static bool TryMesh(Renderer renderer, out Mesh mesh, out Matrix4x4 matrix) {
			mesh = null;
			matrix = renderer.localToWorldMatrix;
			var skinned = renderer as SkinnedMeshRenderer;
			if (skinned != null) {
				if (skinned.sharedMesh == null) return false;
				mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
				skinned.BakeMesh(mesh);
				if (mesh.vertexCount <= 0) {
					UnityEngine.Object.DestroyImmediate(mesh);
					mesh = null;
					return false;
				}
				return true;
			}
			MeshFilter filter = renderer.GetComponent<MeshFilter>();
			if (filter == null || filter.sharedMesh == null) return false;
			mesh = filter.sharedMesh;
			return true;
		}

		static string MeshName(Renderer renderer, Mesh mesh) {
			if (mesh != null && !string.IsNullOrEmpty(mesh.name) && mesh.name != "Skinned Mesh")
				return mesh.name;
			return renderer.gameObject.name;
		}

		static string MaterialName(Renderer renderer) {
			Material source = renderer.sharedMaterial;
			if (source == null || string.IsNullOrEmpty(source.name)) return "(null)";
			return source.name;
		}

		static string AssetName(Renderer renderer) {
			Transform root = renderer.transform.root;
			if (root == null || string.IsNullOrEmpty(root.name)) return "(null)";
			return root.name;
		}

		static void ReleaseMattes() {
			for (int i = 0; i < _mattes.Count; i++) {
				if (_mattes[i] != null) UnityEngine.Object.DestroyImmediate(_mattes[i]);
			}
			_mattes.Clear();
		}

		static Vector2 ProjectionCenter(int viewCameraIndex) {
			if (UserCameras_MGR.instance == null) return new Vector2(0.5f, 0.5f);
			View_UserCamera view = UserCameras_MGR.instance.GetViewCamera(viewCameraIndex);
			if (view == null) return new Vector2(0.5f, 0.5f);
			return view._projectionMat_center;
		}

		static Material Mat() {
			if (_mat != null) return _mat;
			Shader shader = Resources.Load<Shader>("CryptomatteId");
			if (shader == null)
				shader = Shader.Find("Hidden/SPZ/CryptomatteId");
			if (shader == null || shader.name == "Hidden/InternalErrorShader") return null;
			_mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
			return _mat;
		}
	}
}
