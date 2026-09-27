using System.Collections.Generic;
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
		}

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

		public static void BeginDepthLoop() {
			if (!_arm) return;
			_loopOpen = true;
			_notes.Clear();
			ReleaseMattes();
			_lastError = null;
		}

		public static void EndDepthLoop() {
			if (!_loopOpen) return;
			_loopOpen = false;
			_arm = false;
		}

		public static void DrawContrastMatte(Camera depthCamera, int viewCameraIndex, int width, int height) {
			if (!_loopOpen || depthCamera == null || width <= 0 || height <= 0) return;
			Material mat = Mat();
			if (mat == null) {
				_lastError = "CryptomatteId shader missing";
				return;
			}

			var matte = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat) {
				name = "Cryptomatte_" + viewCameraIndex,
				hideFlags = HideFlags.HideAndDontSave,
			};
			matte.Create();
			RenderTexture prev = RenderTexture.active;
			var prevTarget = depthCamera.targetTexture;
			depthCamera.targetTexture = matte;
			depthCamera.cullingMatrix = Matrix4x4.Ortho(-100000f, 100000f, -100000f, 100000f, -100000f, 100000f);
			CameraTools.ShiftViewportCenter_ofProjMat(depthCamera, ProjectionCenter(viewCameraIndex));
			RenderTexture.active = matte;
			GL.Clear(true, true, Color.clear);
			GL.PushMatrix();
			GL.LoadProjectionMatrix(depthCamera.projectionMatrix);
			GL.modelview = depthCamera.worldToCameraMatrix;
			var keys = new List<string>();
			try {
				int mask = depthCamera.cullingMask;
				var renderers = Object.FindObjectsOfType<MeshRenderer>();
				for (int i = 0; i < renderers.Length; i++) {
					MeshRenderer renderer = renderers[i];
					if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
					if ((mask & (1 << renderer.gameObject.layer)) == 0) continue;
					MeshFilter filter = renderer.GetComponent<MeshFilter>();
					if (filter == null || filter.sharedMesh == null) continue;
					string meshName = string.IsNullOrEmpty(filter.sharedMesh.name) ? renderer.gameObject.name : filter.sharedMesh.name;
					if (string.IsNullOrEmpty(meshName)) continue;
					string key = CryptomatteHash.ManifestKey(meshName, viewCameraIndex < 0 ? (int?)null : viewCameraIndex);
					uint bits = CryptomatteHash.Mm3HashFloatBits(key);
					mat.SetFloat("_CryptoId", CryptomatteHash.BitsToFloat(bits));
					if (!mat.SetPass(0)) continue;
					Mesh mesh = filter.sharedMesh;
					for (int s = 0; s < mesh.subMeshCount; s++)
						Graphics.DrawMeshNow(mesh, renderer.localToWorldMatrix, s);
					if (!keys.Contains(key)) keys.Add(key);
				}
			} finally {
				GL.PopMatrix();
				depthCamera.ResetCullingMatrix();
				depthCamera.ResetProjectionMatrix();
				depthCamera.targetTexture = prevTarget;
				RenderTexture.active = prev;
			}
			_mattes.Add(matte);
			_notes.Add(new CameraNote {
				viewCameraIndex = viewCameraIndex,
				width = width,
				height = height,
				meshCount = keys.Count,
				manifestKeys = keys.ToArray(),
			});
		}

		static void ReleaseMattes() {
			for (int i = 0; i < _mattes.Count; i++) {
				if (_mattes[i] != null) Object.DestroyImmediate(_mattes[i]);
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
			Shader shader = Shader.Find("Hidden/SPZ/CryptomatteId");
			if (shader == null) return null;
			_mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
			return _mat;
		}
	}
}
