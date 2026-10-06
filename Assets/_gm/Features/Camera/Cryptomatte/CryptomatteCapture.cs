using System;
using System.Collections;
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
			public int drawnCount;
			public string[] manifestKeys;
			public string[] materialKeys;
			public string[] assetKeys;
		}

		public const int MaxCameras = 6;
		public const int PreviewEdgePx = 354;
		public const string ArmStickyMsg = "Capturing cryptomatte...";
		public const string WriteStickyMsg = "Writing cryptomatte EXR...";
		public const string ListStickyMsg = "Listing cryptomatte object IDs...";

		static readonly PaintUndo_Scheduler PackScheduler = new PaintUndo_Scheduler();
		static bool _packJobRunning;
		static readonly Color PackStickyColor = new Color(1f, 0.92f, 0.55f, 1f);

		static bool _arm;
		static bool _loopOpen;
		static Material _mat;
		static readonly List<CameraNote> _notes = new List<CameraNote>();
		static readonly List<RenderTexture> _mattes = new List<RenderTexture>();
		static readonly List<RenderTexture> _beauties = new List<RenderTexture>();
		static string _lastError;
		static string _lastPreviewPath;
		static string _lastWrittenExr;
		static readonly List<string> _lastWrittenExrs = new List<string>();

		public static bool IsArmed => _arm;
		public static string LastPreviewPath => _lastPreviewPath;
		public static string LastWrittenExr => _lastWrittenExr;
		public static IReadOnlyList<string> LastWrittenExrs => _lastWrittenExrs;
		public static IReadOnlyList<CameraNote> Notes => _notes;
		public static string LastError => _lastError;
		public static bool IsPackJobRunning => _packJobRunning;
		public static int CapturedMatteCount => _mattes.Count;
		public static int CapturedWidth => _notes.Count > 0 ? _notes[0].width : 0;
		public static int CapturedHeight => _notes.Count > 0 ? _notes[0].height : 0;

		public static PaintUndo_Scheduler SchedulerForPack() {
			if (PaintUndo_MGR.instance != null)
				PaintUndo_MGR.instance?.CopyRestoreSchedulerPolicyTo(PackScheduler);
			PackScheduler.restoreBudgetPolicy = RestoreBudgetPolicy.Thompson;
			return PackScheduler;
		}

		public static bool TryBeginPackJob() {
			if (_packJobRunning) return false;
			_packJobRunning = true;
			return true;
		}

		public static void EndPackJob() {
			_packJobRunning = false;
		}

		public static void ShowPackSticky(string msg) {
			var status = Viewport_StatusText.instance;
			if (status == null) return;
			status.SetProgressVisible(true);
			status.ShowStickyMsg(msg, PackStickyColor);
			status.ReportProgress(0f);
		}

		public static void StopPackSticky(string msg) {
			var status = Viewport_StatusText.instance;
			if (status == null) return;
			status.StopStickyMsg(msg);
			status.ReportProgress(0f);
			status.SetProgressVisible(false);
		}

		public static void ReportPackProgress(float total01) {
			Viewport_StatusText.instance?.ReportProgress(total01);
		}

		public static void ClearLastError() {
			_lastError = null;
		}

		public static void NoteManifestPixelMismatch() {
			if (string.IsNullOrEmpty(_lastError))
				_lastError = "Object names were read from the cryptomatte manifest; pixel hashes did not match those names";
		}

		public static void Arm() {
			_arm = true;
			_lastError = null;
		}

		static bool _replacedThisLoop;
		static int _skippedEmpty;
		static int _unreachableSlots;
		static int _armSlice;
		static int _armSliceCount;
		static bool _armSliced;
		static bool _depthTick;

		public static int SkippedEmptyCameras => _skippedEmpty;
		public static int UnreachableViewCameras => _unreachableSlots;

		public static void BeginSlicedArm(int slotCount) {
			_armSliced = slotCount > 1;
			_armSlice = 0;
			_armSliceCount = Mathf.Max(0, slotCount);
		}

		public static void SetArmSlice(int slice) {
			_armSlice = slice;
		}

		public static void ClearSlicedArm() {
			_armSliced = false;
			_armSlice = 0;
			_armSliceCount = 0;
		}

		public static void InvokeArmedDepth() {
			if (Update_callbacks_MGR.content_depthRender == null)
				throw new InvalidOperationException("Depth cameras are not ready");
			_depthTick = true;
			try {
				Update_callbacks_MGR.content_depthRender.Invoke();
			} finally {
				_depthTick = false;
			}
		}

		public static void BeginDepthLoop() {
			if (!_arm || !_depthTick) return;
			_loopOpen = true;
			bool first = !_armSliced || _armSlice == 0;
			if (first) {
				_replacedThisLoop = false;
				_skippedEmpty = 0;
				_unreachableSlots = 0;
				_lastError = null;
				Discard();
			}
		}

		public static void EndDepthLoop() {
			if (!_loopOpen) return;
			_loopOpen = false;
			bool last = !_armSliced || _armSliceCount <= 0 || _armSlice >= _armSliceCount - 1;
			if (!last) return;
			_arm = false;
			ClearSlicedArm();
			CompactMattesByViewCamera();
			if (!_replacedThisLoop && string.IsNullOrEmpty(_lastError))
				_lastError = "Depth cameras did not draw a cryptomatte";
		}

		public static void Discard() {
			ReleaseMattes();
			_notes.Clear();
		}

		static void CompactMattesByViewCamera() {
			int n = _notes.Count;
			if (n <= 0 || n != _mattes.Count) return;
			while (_beauties.Count < n) _beauties.Add(null);
			var last = new SortedDictionary<int, int>();
			for (int i = 0; i < n; i++)
				last[_notes[i].viewCameraIndex] = i;
			bool already = last.Count == n;
			if (already) {
				int expect = 0;
				foreach (var kv in last) {
					if (kv.Value != expect) { already = false; break; }
					expect++;
				}
			}
			if (already) return;
			var keepNotes = new List<CameraNote>();
			var keepMattes = new List<RenderTexture>();
			var keepBeauties = new List<RenderTexture>();
			var keepIdx = new HashSet<int>(last.Values);
			for (int i = 0; i < n; i++) {
				if (!keepIdx.Contains(i)) {
					ReleaseRt(_mattes[i]);
					ReleaseRt(_beauties[i]);
				}
			}
			foreach (var kv in last) {
				int i = kv.Value;
				keepNotes.Add(_notes[i]);
				keepMattes.Add(_mattes[i]);
				keepBeauties.Add(_beauties[i]);
			}
			_notes.Clear();
			_notes.AddRange(keepNotes);
			_mattes.Clear();
			_mattes.AddRange(keepMattes);
			_beauties.Clear();
			_beauties.AddRange(keepBeauties);
		}

		public static void AbortArm() {
			_arm = false;
			_loopOpen = false;
			_depthTick = false;
			_lastArmedSlotCount = 0;
			ClearSlicedArm();
			Discard();
			PopCaptureViewCameras();
		}

		public static void NoteUnreachableSlot(int viewCameraIndex) {
			if (!_loopOpen) return;
			_unreachableSlots++;
		}

		public static void DrawContrastMatte(Camera depthCamera, int viewCameraIndex, int width, int height) {
			if (!_loopOpen || depthCamera == null || width <= 0 || height <= 0) return;
			if (viewCameraIndex < 0) return;
			if (_replacedThisLoop && _mattes.Count >= MaxCameras) {
				NoteUnreachableSlot(viewCameraIndex);
				return;
			}
			if (ModelsHandler_3D.instance == null) {
				_lastError = "No 3D model is loaded";
				return;
			}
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
			bool prevMsaa = depthCamera.allowMSAA;
			Camera prevCurrent = Camera.current;
			bool prevSrgb = GL.sRGBWrite;
			var keys = new List<string>();
			var materialKeys = new List<string>();
			var assetKeys = new List<string>();
			bool pushed = false;
			bool stored = false;
			RenderTexture beauty = null;
			try {
				depthCamera.aspect = width / (float)height;
				AlignDepthCameraToViewSlot(depthCamera, viewCameraIndex);
				depthCamera.allowHDR = true;
				depthCamera.allowMSAA = false;
				depthCamera.targetTexture = matte;
				depthCamera.cullingMatrix = Matrix4x4.Ortho(-100000f, 100000f, -100000f, 100000f, -100000f, 100000f);
				RenderTexture.active = matte;
				GL.sRGBWrite = false;
				GL.Clear(true, true, Color.clear);
				GL.PushMatrix();
				pushed = true;
				BindImmediateClip(depthCamera);
				int mask = depthCamera.cullingMask;
				int? cam = ManifestCameraToken(viewCameraIndex);
				Renderer[] renderers = ModelRenderers();
				Matrix4x4 clip = GL.GetGPUProjectionMatrix(depthCamera.projectionMatrix, true) * depthCamera.worldToCameraMatrix;
				int drawn = 0;
				drawn += DrawRenderers(mat, mask, cam, keys, materialKeys, assetKeys, renderers, clip);
				if (drawn <= 0) {
					_skippedEmpty++;
				} else {
					try {
						beauty = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat) {
							name = "CryptomatteBeauty_" + viewCameraIndex,
							hideFlags = HideFlags.HideAndDontSave,
							antiAliasing = 1,
							filterMode = FilterMode.Point,
							useMipMap = false,
						};
						if (!beauty.Create() || !beauty.IsCreated()) {
							ReleaseRt(beauty);
							beauty = null;
							if (string.IsNullOrEmpty(_lastError))
								_lastError = "Cryptomatte beauty pass skipped";
						} else {
							depthCamera.targetTexture = beauty;
							RenderTexture.active = beauty;
							GL.sRGBWrite = false;
							GL.Clear(true, true, Color.clear);
							BindImmediateClip(depthCamera);
							var objects = Objects_Renderer_MGR.instance;
							if (objects != null)
								objects.TemporaryPreventWireframe_onSelected(true);
							try {
								DrawBeauty(mask, renderers);
							} finally {
								if (objects != null)
									objects.TemporaryPreventWireframe_onSelected(false);
							}
						}
					} catch (Exception beautyEx) {
						ReleaseRt(beauty);
						beauty = null;
						if (string.IsNullOrEmpty(_lastError))
							_lastError = beautyEx.Message;
					}
					_mattes.Add(matte);
					_beauties.Add(beauty);
					_notes.Add(new CameraNote {
						viewCameraIndex = viewCameraIndex,
						width = width,
						height = height,
						meshCount = keys.Count,
						drawnCount = drawn,
						manifestKeys = keys.ToArray(),
						materialKeys = materialKeys.ToArray(),
						assetKeys = assetKeys.ToArray(),
					});
					stored = true;
				}
			} catch (Exception ex) {
				_lastError = ex.Message;
			} finally {
				if (pushed) GL.PopMatrix();
				Camera.SetupCurrent(prevCurrent);
				GL.sRGBWrite = prevSrgb;
				depthCamera.ResetCullingMatrix();
				depthCamera.ResetProjectionMatrix();
				depthCamera.allowHDR = prevHdr;
				depthCamera.allowMSAA = prevMsaa;
				depthCamera.targetTexture = prevTarget;
				RenderTexture.active = prev;
			}
			if (!stored) {
				if (_mattes.Count > 0 && _mattes[_mattes.Count - 1] == matte)
					_mattes.RemoveAt(_mattes.Count - 1);
				if (_beauties.Count > 0 && _beauties[_beauties.Count - 1] == beauty)
					_beauties.RemoveAt(_beauties.Count - 1);
				while (_notes.Count > _mattes.Count)
					_notes.RemoveAt(_notes.Count - 1);
				ReleaseRt(matte);
				ReleaseRt(beauty);
			}
		}

		static int _previewMatteIndex;

		static int PreviewMatteIndex() {
			if (_notes.Count == 0 || _notes.Count != _mattes.Count) return 0;
			if (_previewMatteIndex >= 0 && _previewMatteIndex < _notes.Count)
				return _previewMatteIndex;
			int cur = UserCameras_MGR.instance != null
				? UserCameras_MGR.instance.CurrentViewCameraIndex
				: 0;
			for (int i = 0; i < _notes.Count; i++) {
				if (_notes[i].viewCameraIndex == cur) return i;
			}
			return 0;
		}

		public static int PreviewCameraCount() {
			if (_notes.Count > 0 && _notes.Count == _mattes.Count) return _notes.Count;
			return ListDiskPreviewCamIndices(ResolveDirectory(null)).Length;
		}

		public static int PreviewViewCameraIndex() {
			if (_notes.Count > 0 && _notes.Count == _mattes.Count) {
				int ix = Mathf.Clamp(_previewMatteIndex, 0, _notes.Count - 1);
				return _notes[ix].viewCameraIndex;
			}
			int[] cams = ListDiskPreviewCamIndices(ResolveDirectory(null));
			if (cams.Length == 0) return -1;
			int di = Mathf.Clamp(_previewMatteIndex, 0, cams.Length - 1);
			return cams[di];
		}

		public static string PreviewCamPngName(int viewCameraIndex) {
			return "cryptomatte_preview_cam" + viewCameraIndex.ToString() + ".png";
		}

		public static string WritePreviewPng(string directory) {
			return WritePreviewPng(directory, null);
		}

		public static string WritePreviewPng(string directory, int? viewCameraIndex) {
			if (_mattes.Count == 0 || _notes.Count != _mattes.Count)
				return CyclePreviewFromDisk(directory, 0, viewCameraIndex);
			directory = ResolveDirectory(directory);
			Directory.CreateDirectory(directory);
			for (int i = 0; i < _notes.Count; i++) {
				try { WriteOneClownPng(directory, i); }
				catch (Exception ex) {
					if (string.IsNullOrEmpty(_lastError))
						_lastError = ex.Message;
				}
			}
			int ix = 0;
			if (viewCameraIndex != null) {
				for (int i = 0; i < _notes.Count; i++) {
					if (_notes[i].viewCameraIndex == viewCameraIndex.Value) { ix = i; break; }
				}
			} else {
				ix = PreviewMatteIndex();
			}
			_previewMatteIndex = ix;
			return PublishPreviewCopy(directory, _notes[ix].viewCameraIndex);
		}

		public static string CyclePreviewPng(string directory, int step) {
			if (_mattes.Count > 0 && _notes.Count == _mattes.Count) {
				directory = ResolveDirectory(directory);
				Directory.CreateDirectory(directory);
				for (int i = 0; i < _notes.Count; i++) {
					string one = Path.Combine(directory, PreviewCamPngName(_notes[i].viewCameraIndex));
					if (!File.Exists(one)) {
						try { WriteOneClownPng(directory, i); }
						catch (Exception ex) {
							if (string.IsNullOrEmpty(_lastError))
								_lastError = ex.Message;
						}
					}
				}
				int n = _notes.Count;
				_previewMatteIndex = Mod(_previewMatteIndex + step, n);
				return PublishPreviewCopy(directory, _notes[_previewMatteIndex].viewCameraIndex);
			}
			return CyclePreviewFromDisk(directory, step, null);
		}

		static string CyclePreviewFromDisk(string directory, int step, int? viewCameraIndex) {
			directory = ResolveDirectory(directory);
			EnsureDiskClownPreviews(directory);
			int[] cams = ListDiskPreviewCamIndices(directory);
			if (cams.Length == 0)
				throw new InvalidOperationException("No per-camera clown previews yet. Arm Capture (or Write EXR) again.");
			int ix;
			if (viewCameraIndex != null) {
				ix = 0;
				for (int i = 0; i < cams.Length; i++) {
					if (cams[i] == viewCameraIndex.Value) { ix = i; break; }
				}
			} else {
				ix = Mod(_previewMatteIndex + step, cams.Length);
			}
			_previewMatteIndex = ix;
			return PublishPreviewCopy(directory, cams[ix]);
		}

		static int Mod(int v, int n) {
			if (n <= 0) return 0;
			int r = v % n;
			return r < 0 ? r + n : r;
		}

		static int[] ListDiskPreviewCamIndices(string directory) {
			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
				return Array.Empty<int>();
			var list = new List<int>();
			string[] files;
			try { files = Directory.GetFiles(directory, "cryptomatte_preview_cam*.png"); }
			catch { return Array.Empty<int>(); }
			for (int i = 0; i < files.Length; i++) {
				string stem = Path.GetFileNameWithoutExtension(files[i]) ?? "";
				const string prefix = "cryptomatte_preview_cam";
				if (stem.Length <= prefix.Length || !stem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
					continue;
				if (int.TryParse(stem.Substring(prefix.Length), out int cam) && !list.Contains(cam))
					list.Add(cam);
			}
			list.Sort();
			return list.ToArray();
		}

		static int[] ListDiskExrCamIndices(string directory) {
			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
				return Array.Empty<int>();
			var list = new List<int>();
			string[] files;
			try { files = Directory.GetFiles(directory, "cryptomatte_cam*.exr"); }
			catch { return Array.Empty<int>(); }
			for (int i = 0; i < files.Length; i++) {
				int cam = ViewCameraIndexFromExrPath(files[i]);
				if (cam >= 0 && !list.Contains(cam))
					list.Add(cam);
			}
			list.Sort();
			return list.ToArray();
		}

		static void EnsureDiskClownPreviews(string directory) {
			if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
				return;
			int[] exrs = ListDiskExrCamIndices(directory);
			for (int i = 0; i < exrs.Length; i++) {
				int cam = exrs[i];
				string png = Path.Combine(directory, PreviewCamPngName(cam));
				if (File.Exists(png)) continue;
				string exr = Path.Combine(directory, "cryptomatte_cam" + cam.ToString() + ".exr");
				if (!File.Exists(exr)) continue;
				try { WriteClownPngFromExr(exr, png); }
				catch { /* leave this camera out; others still cycle */ }
			}
		}

		static void WriteClownPngFromExr(string exrPath, string pngPath) {
			CryptomatteExrWriter.CryptoC6 c6 = CryptomatteExrWriter.PackStrategyAC6(exrPath, false);
			if (c6.Chw == null || c6.Width <= 0 || c6.Height <= 0 || c6.Channels < 2)
				throw new InvalidOperationException("EXR has no rank-0 clown to preview");
			int srcW = c6.Width;
			int srcH = c6.Height;
			int plane = srcW * srcH;
			if (c6.Chw.Length < plane * 2)
				throw new InvalidOperationException("EXR C=6 buffer is too small for clown preview");
			int dstW = Mathf.Min(PreviewEdgePx, srcW);
			int dstH = Mathf.Max(1, srcH * dstW / srcW);
			var preview = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
			try {
			var colors = new Color32[dstW * dstH];
			for (int y = 0; y < dstH; y++) {
				int srcY = y * srcH / dstH;
				for (int x = 0; x < dstW; x++) {
					int srcX = x * srcW / dstW;
					int p = srcY * srcW + srcX;
					uint bits = (uint)BitConverter.ToInt32(BitConverter.GetBytes(c6.Chw[p]), 0);
					float cov = c6.Chw[plane + p];
					byte r = (byte)(bits & 255u);
					byte g = (byte)((bits >> 8) & 255u);
					byte b = (byte)((bits >> 16) & 255u);
					if (cov <= 0f) { r = 0; g = 0; b = 0; }
					colors[y * dstW + x] = new Color32(r, g, b, 255);
				}
			}
			preview.SetPixels32(colors);
			preview.Apply(false, false);
			Directory.CreateDirectory(Path.GetDirectoryName(pngPath) ?? ".");
			File.WriteAllBytes(pngPath, preview.EncodeToPNG());
			} finally {
				UnityEngine.Object.DestroyImmediate(preview);
			}
		}

		static string PublishPreviewCopy(string directory, int viewCameraIndex) {
			string src = Path.Combine(directory, PreviewCamPngName(viewCameraIndex));
			if (!File.Exists(src))
				throw new InvalidOperationException("No clown preview for camera " + viewCameraIndex);
			string path = Path.Combine(directory, "cryptomatte_preview.png");
			File.Copy(src, path, true);
			_lastPreviewPath = src;
			return src;
		}

		static void WriteOneClownPng(string directory, int matteIndex) {
			CameraNote note = _notes[matteIndex];
			byte[] raw = ReadMatteBytes(_mattes[matteIndex], note.width, note.height);
			int srcW = note.width;
			int srcH = note.height;
			int stride = PixelStride(raw, srcW, srcH);
			int dstW = Mathf.Min(PreviewEdgePx, srcW);
			int dstH = Mathf.Max(1, srcH * dstW / srcW);
			var preview = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
			try {
			var colors = new Color32[dstW * dstH];
			for (int y = 0; y < dstH; y++) {
				int srcY = y * srcH / dstH;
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
			string path = Path.Combine(directory, PreviewCamPngName(note.viewCameraIndex));
			File.WriteAllBytes(path, preview.EncodeToPNG());
			} finally {
				UnityEngine.Object.DestroyImmediate(preview);
			}
		}

		static void PrepareWriteExrs(string directory, out string dir, out List<string> paths) {
			CompactMattesByViewCamera();
			dir = ResolveDirectory(directory);
			if (_mattes.Count == 0) throw new InvalidOperationException("No cryptomatte capture to write");
			if (_notes.Count != _mattes.Count) throw new InvalidOperationException("cryptomatte capture notes do not match the mattes");
			while (_beauties.Count < _mattes.Count) _beauties.Add(null);
			for (int i = 0; i < _notes.Count; i++) {
				if (_notes[i].drawnCount <= 0)
					throw new InvalidOperationException("camera " + _notes[i].viewCameraIndex + " captured no visible meshes");
			}
			Directory.CreateDirectory(dir);
			paths = new List<string>();
			_lastWrittenExrs.Clear();
		}

		static void WriteOneMatteExr(string directory, int i, List<string> paths) {
			FlushStagedExr(directory, StageMatteExr(i), i, paths);
		}

		struct StagedExr {
			public CameraNote note;
			public float[] id;
			public float[] matId;
			public float[] assetId;
			public float[] cov;
			public float[] combined;
		}

		static StagedExr StageMatteExr(int i) {
			CameraNote note = _notes[i];
			byte[] raw = ReadMatteBytes(_mattes[i], note.width, note.height);
			int count = note.width * note.height;
			int stride = PixelStride(raw, note.width, note.height);
			var staged = new StagedExr {
				note = note,
				id = new float[count],
				matId = new float[count],
				assetId = new float[count],
				cov = new float[count],
			};
			for (int p = 0; p < count; p++) {
				int o = p * stride;
				staged.id[p] = BitConverter.ToSingle(raw, o);
				staged.matId[p] = BitConverter.ToSingle(raw, o + 4);
				staged.assetId[p] = BitConverter.ToSingle(raw, o + 8);
				staged.cov[p] = BitConverter.ToSingle(raw, o + 12);
			}
			if (i < _beauties.Count && _beauties[i] != null)
				staged.combined = ReadCombined(ReadMatteBytes(_beauties[i], note.width, note.height), note.width, note.height);
			else
				staged.combined = new float[count * 4];
			return staged;
		}

		static void FlushStagedExr(string directory, StagedExr staged, int i, List<string> paths) {
			CameraNote note = staged.note;
			string file = Path.Combine(directory, "cryptomatte_cam" + note.viewCameraIndex.ToString() + ".exr");
			CryptomatteExrWriter.WriteObjectMatte(file, note.width, note.height, staged.id, staged.cov, note.manifestKeys, staged.matId, staged.assetId, note.materialKeys, note.assetKeys, staged.combined);
			paths.Add(file);
			_lastWrittenExrs.Add(file);
			if (i == 0)
				_lastWrittenExr = file;
			string sidecar = Path.ChangeExtension(file, ".json");
			if (File.Exists(sidecar))
				paths.Add(sidecar);
			try {
				paths.Add(WriteBeautyPng(directory, note, staged.combined));
			} catch { }
		}

		static void TryAppendPreview(string directory, List<string> paths) {
			try {
				paths.Add(WritePreviewPng(directory));
			} catch (Exception previewEx) {
				if (string.IsNullOrEmpty(_lastError))
					_lastError = previewEx.Message;
			}
		}

		public static string[] WriteExrs(string directory) {
			PrepareWriteExrs(directory, out string dir, out List<string> paths);
			for (int i = 0; i < _mattes.Count; i++)
				WriteOneMatteExr(dir, i, paths);
			TryAppendPreview(dir, paths);
			return paths.ToArray();
		}

		/// <summary>
		/// One camera EXR per paint-scheduler tick (Thompson arms + hitch budget), then yield so uGUI stays live.
		/// </summary>
		public static IEnumerator CoWriteExrs(string directory, Action<string[]> ok, Action<string> fail) {
			string dir;
			List<string> paths;
			try {
				PrepareWriteExrs(directory, out dir, out paths);
			} catch (Exception ex) {
				fail?.Invoke(ex.Message);
				yield break;
			}
			PaintUndo_Scheduler sched = SchedulerForPack();
			int n = _mattes.Count;
			sched.BeginCollapseCompositeSession(
				Mathf.Max(1, CapturedWidth), Mathf.Max(1, CapturedHeight), n);
			yield return null;
			int i = 0;
			string firstCameraError = null;
			while (i < n) {
				float dt = Time.unscaledDeltaTime;
				if (dt <= 1e-4f) dt = 1f / 60f;
				sched.BeginRestoreTick(dt);
				sched.GetFrameBudget(n - i, out float budgetMs, out int maxSlices);
				if (maxSlices < 1) maxSlices = 1;
				maxSlices = 1;
				float start = Time.realtimeSinceStartup;
				int uploaded = 0;
				while (uploaded < maxSlices && i < n) {
					if ((Time.realtimeSinceStartup - start) * 1000f >= budgetMs && uploaded > 0) break;
					StagedExr staged;
					try {
						staged = StageMatteExr(i);
					} catch (Exception ex) {
						Debug.LogWarning("[CryptomatteCapture] Skipping camera EXR: " + ex.Message);
						if (firstCameraError == null) firstCameraError = ex.Message;
						if (string.IsNullOrEmpty(_lastError)) _lastError = ex.Message;
						i++;
						uploaded++;
						continue;
					}
					yield return null;
					try {
						FlushStagedExr(dir, staged, i, paths);
					} catch (Exception ex) {
						Debug.LogWarning("[CryptomatteCapture] Skipping camera EXR: " + ex.Message);
						if (firstCameraError == null) firstCameraError = ex.Message;
						if (string.IsNullOrEmpty(_lastError)) _lastError = ex.Message;
						i++;
						uploaded++;
						continue;
					}
					i++;
					uploaded++;
				}
				sched.RegisterRestoreBanditObservation((Time.realtimeSinceStartup - start) * 1000f, uploaded);
				ReportPackProgress(n <= 0 ? 1f : 0.5f * i / n);
				yield return null;
			}
			TryAppendPreview(dir, paths);
			if (paths.Count == 0) {
				fail?.Invoke(string.IsNullOrEmpty(firstCameraError) ? "EXR write produced no files" : firstCameraError);
				yield break;
			}
			ok?.Invoke(paths.ToArray());
		}

		public static string ResolveDirectory(string directory) {
			string root = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "Cryptomatte"));
			if (string.IsNullOrWhiteSpace(directory))
				return root;
			directory = directory.Trim().Trim('"');
			if (!Path.IsPathRooted(directory)) {
				string full = Path.GetFullPath(Path.Combine(root, directory));
				EnsureInsideCryptomatteRoot(full, root);
				return full;
			}
			return Path.GetFullPath(directory);
		}

		public static string ResolveExrFile(string path) {
			path = (path ?? "").Trim().Trim('"');
			if (string.IsNullOrEmpty(path))
				return _lastWrittenExr ?? "";
			if (!Path.IsPathRooted(path)) {
				string root = ResolveDirectory(null);
				string full = Path.GetFullPath(Path.Combine(root, path));
				EnsureInsideCryptomatteRoot(full, root);
				return full;
			}
			return Path.GetFullPath(path);
		}

		public static int ViewCameraIndexFromExrPath(string path) {
			if (string.IsNullOrEmpty(path)) return -1;
			string stem = Path.GetFileNameWithoutExtension(path) ?? "";
			const string prefix = "cryptomatte_cam";
			if (stem.Length <= prefix.Length || !stem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				return -1;
			return int.TryParse(stem.Substring(prefix.Length), out int ix) ? ix : -1;
		}

		public static string[] WrittenExrFilesStillOnDisk() {
			string seed = null;
			for (int i = 0; i < _lastWrittenExrs.Count; i++) {
				string p = _lastWrittenExrs[i];
				if (!string.IsNullOrEmpty(p) && File.Exists(p) && p.EndsWith(".exr", StringComparison.OrdinalIgnoreCase)) {
					seed = p;
					break;
				}
			}
			if (string.IsNullOrEmpty(seed) && !string.IsNullOrEmpty(_lastWrittenExr) && File.Exists(_lastWrittenExr))
				seed = _lastWrittenExr;
			if (!string.IsNullOrEmpty(seed)) {
				string dir = Path.GetDirectoryName(seed);
				if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) {
					string[] glob = GlobCamExrs(dir);
					if (glob.Length > 0) return glob;
				}
				return new[] { seed };
			}
			return Array.Empty<string>();
		}

		public static string[] ResolveExrFiles(string requested) {
			requested = (requested ?? "").Trim().Trim('"');
			if (!string.IsNullOrEmpty(requested)) {
				string full = Path.IsPathRooted(requested)
					? Path.GetFullPath(requested)
					: ResolveExrFile(requested);
				if (Directory.Exists(full)) {
					if (!Path.IsPathRooted(requested))
						EnsureInsideCryptomatteRoot(full, ResolveDirectory(null));
					return GlobCamExrs(full);
				}
				if (File.Exists(full)) {
					string[] siblings = SiblingCamExrs(full);
					if (siblings.Length > 0) return siblings;
					return new[] { full };
				}
				return new[] { ResolveExrFile(requested) };
			}
			return WrittenExrFilesStillOnDisk();
		}

		static string[] SiblingCamExrs(string file) {
			if (ViewCameraIndexFromExrPath(file) < 0) return new string[0];
			string dir = Path.GetDirectoryName(file);
			if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return new string[0];
			return GlobCamExrs(dir);
		}

		static string[] GlobCamExrs(string directory) {
			string[] glob;
			try { glob = Directory.GetFiles(directory, "cryptomatte_cam*.exr"); }
			catch { return new string[0]; }
			var found = new List<string>();
			if (glob != null) {
				for (int g = 0; g < glob.Length; g++) {
					if (!string.IsNullOrEmpty(glob[g]) && ViewCameraIndexFromExrPath(glob[g]) >= 0)
						found.Add(glob[g]);
				}
			}
			found.Sort((a, b) => ViewCameraIndexFromExrPath(a).CompareTo(ViewCameraIndexFromExrPath(b)));
			return found.ToArray();
		}

		public static int[] KnownCaptureCameraIndices() {
			var set = new SortedSet<int>();
			for (int i = 0; i < _notes.Count; i++)
				set.Add(_notes[i].viewCameraIndex);
			for (int i = 0; i < _lastWrittenExrs.Count; i++) {
				string p = _lastWrittenExrs[i];
				if (string.IsNullOrEmpty(p) || !File.Exists(p)) continue;
				int ix = ViewCameraIndexFromExrPath(p);
				if (ix >= 0) set.Add(ix);
			}
			if (set.Count == 0) {
				string[] disk = WrittenExrFilesStillOnDisk();
				for (int i = 0; i < disk.Length; i++) {
					int ix = ViewCameraIndexFromExrPath(disk[i]);
					if (ix >= 0) set.Add(ix);
				}
			}
			var arr = new int[set.Count];
			set.CopyTo(arr);
			return arr;
		}

		static void EnsureInsideCryptomatteRoot(string full, string root) {
			string prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				+ Path.DirectorySeparatorChar;
			if (!full.Equals(root, StringComparison.OrdinalIgnoreCase)
				&& !full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				throw new InvalidOperationException("EXR folder must stay under Cryptomatte");
		}

		static int PixelStride(byte[] raw, int width, int height) {
			int count = width * height;
			if (raw == null || count <= 0 || raw.Length < count * 16 || raw.Length % count != 0)
				throw new InvalidOperationException("cryptomatte readback was not float RGBA");
			int stride = raw.Length / count;
			if (stride < 16)
				throw new InvalidOperationException("cryptomatte readback was not float RGBA");
			return stride;
		}

		static Renderer[] ModelRenderers() {
			if (ModelsHandler_3D.instance == null) return Array.Empty<Renderer>();
			var copy = new List<Renderer>();
			var list = ModelsHandler_3D.instance.renderers;
			if (list != null) {
				for (int i = 0; i < list.Count; i++) {
					if (list[i] != null) copy.Add(list[i]);
				}
			}
			if (copy.Count == 0) {
				var meshes = ModelsHandler_3D.instance.meshes;
				if (meshes != null) {
					for (int i = 0; i < meshes.Count; i++) {
						Renderer r = meshes[i] != null ? meshes[i]._meshRenderer : null;
						if (r != null) copy.Add(r);
					}
				}
			}
			return copy.Count == 0 ? Array.Empty<Renderer>() : copy.ToArray();
		}

		static int DrawRenderers(Material mat, int mask, int? cam, List<string> keys, List<string> materialKeys, List<string> assetKeys, Renderer[] renderers, Matrix4x4 clip) {
			if (renderers == null) return 0;
			int viewLayer = LayerMask.GetMask("Geometry", "Default", "Geometry Hidden");
			if (viewLayer == 0) viewLayer = mask;
			int drawn = 0;
			for (int i = 0; i < renderers.Length; i++) {
				Renderer renderer = renderers[i];
				if (renderer == null) continue;
				if ((viewLayer & (1 << renderer.gameObject.layer)) == 0) continue;
				if (renderer.GetComponentInParent<SD_3D_Mesh>(true) == null) continue;
				if (renderer.GetComponentInParent<Canvas>() != null) continue;
				if (renderer.GetComponentInParent<CameraOrbit_ClickPivot>() != null) continue;
				bool inDepth = (mask & (1 << renderer.gameObject.layer)) != 0;
				if (!inDepth || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
				if (!TryMesh(renderer, out Mesh mesh, out Matrix4x4 matrix)) continue;
				bool baked = renderer is SkinnedMeshRenderer;
				string meshName = MeshName(renderer, mesh);
				if (string.IsNullOrEmpty(meshName)) {
					if (baked) UnityEngine.Object.DestroyImmediate(mesh);
					continue;
				}
				string key = UniqueObjectKey(keys, meshName, cam, renderer);
				string materialKey = CryptomatteHash.ManifestKey(MaterialName(renderer), cam);
				string assetKey = CryptomatteHash.ManifestKey(AssetName(renderer), cam);
				mat.SetMatrix("_CryptoVP", clip);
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
				drawn++;
				if (!keys.Contains(key)) keys.Add(key);
				if (!materialKeys.Contains(materialKey)) materialKeys.Add(materialKey);
				if (!assetKeys.Contains(assetKey)) assetKeys.Add(assetKey);
			}
			return drawn;
		}

		static void BindImmediateClip(Camera depthCamera) {
			Camera.SetupCurrent(depthCamera);
			GL.LoadProjectionMatrix(GL.GetGPUProjectionMatrix(depthCamera.projectionMatrix, true));
			GL.modelview = depthCamera.worldToCameraMatrix;
		}

		static void DrawBeauty(int mask, Renderer[] renderers) {
			if (renderers == null) return;
			int viewLayer = LayerMask.GetMask("Geometry", "Default", "Geometry Hidden");
			if (viewLayer == 0) viewLayer = mask;
			for (int i = 0; i < renderers.Length; i++) {
				Renderer renderer = renderers[i];
				if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
				if ((viewLayer & (1 << renderer.gameObject.layer)) == 0) continue;
				if ((mask & (1 << renderer.gameObject.layer)) == 0) continue;
				if (renderer.GetComponentInParent<SD_3D_Mesh>(true) == null) continue;
				if (renderer.GetComponentInParent<Canvas>() != null) continue;
				if (renderer.GetComponentInParent<CameraOrbit_ClickPivot>() != null) continue;
				if (!TryMesh(renderer, out Mesh mesh, out Matrix4x4 matrix)) continue;
				bool baked = renderer is SkinnedMeshRenderer;
				Material[] sources = renderer.sharedMaterials;
				try {
					for (int s = 0; s < mesh.subMeshCount; s++) {
						Material source = sources != null && s < sources.Length && sources[s] != null
							? sources[s]
							: renderer.sharedMaterial;
						if (source == null || !source.SetPass(0)) continue;
						Graphics.DrawMeshNow(mesh, matrix, s);
					}
				} finally {
					if (baked) UnityEngine.Object.DestroyImmediate(mesh);
				}
			}
		}

		static string UniqueObjectKey(List<string> keys, string meshName, int? cam, Renderer renderer) {
			string key = CryptomatteHash.ManifestKey(meshName, cam);
			if (!keys.Contains(key)) return key;
			string meshId = MeshStableId(renderer);
			key = CryptomatteHash.ManifestKey(meshName + "_" + meshId, cam);
			int n = 2;
			while (keys.Contains(key)) {
				key = CryptomatteHash.ManifestKey(meshName + "_" + meshId + "_" + n, cam);
				n++;
			}
			return key;
		}

		static string MeshStableId(Renderer renderer) {
			var mesh3d = renderer.GetComponentInParent<SD_3D_Mesh>(true);
			if (mesh3d != null) return mesh3d.unique_id.ToString();
			return renderer.GetInstanceID().ToString();
		}

		static byte[] ReadMatteBytes(RenderTexture matte, int width, int height) {
			if (matte == null || matte.width != width || matte.height != height)
				throw new InvalidOperationException("cryptomatte readback size did not match the capture");
			var tex = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
			RenderTexture prev = RenderTexture.active;
			try {
				RenderTexture.active = matte;
				tex.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
				tex.Apply(false, false);
				byte[] raw = tex.GetRawTextureData();
				if (raw == null || raw.Length < width * height * 16)
					throw new InvalidOperationException("cryptomatte readback was not float RGBA");
				return raw;
			} finally {
				RenderTexture.active = prev;
				UnityEngine.Object.DestroyImmediate(tex);
			}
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
			var mesh3d = renderer.GetComponentInParent<SD_3D_Mesh>(true);
			Mesh named = mesh;
			if ((named == null || named.name == "Skinned Mesh") && mesh3d != null)
				named = mesh3d._sharedMesh;
			if (named != null && !string.IsNullOrEmpty(named.name) && named.name != "Skinned Mesh")
				return CleanMeshLabel(named.name);
			return CleanMeshLabel(renderer.gameObject.name);
		}

		static string CleanMeshLabel(string name) {
			if (string.IsNullOrEmpty(name)) return name;
			const string clone = " (Clone)";
			const string inst = " (Instance)";
			if (name.EndsWith(clone, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - clone.Length);
			if (name.EndsWith(inst, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - inst.Length);
			return name;
		}

		static string MaterialName(Renderer renderer) {
			Material source = renderer.sharedMaterial;
			if (source == null || string.IsNullOrEmpty(source.name)) return "(null)";
			string name = source.name;
			const string inst = " (Instance)";
			if (name.EndsWith(inst, StringComparison.Ordinal))
				name = name.Substring(0, name.Length - inst.Length);
			return name;
		}

		static string AssetName(Renderer renderer) {
			if (ModelsHandler_3D.instance != null) {
				string model = ModelsHandler_3D.instance.currModelRootGO_name();
				if (!string.IsNullOrEmpty(model)) return model;
			}
			Transform root = renderer.transform.root;
			if (root == null || string.IsNullOrEmpty(root.name)) return "(null)";
			return root.name;
		}

		static void ReleaseMattes() {
			for (int i = 0; i < _mattes.Count; i++)
				ReleaseRt(_mattes[i]);
			_mattes.Clear();
			for (int i = 0; i < _beauties.Count; i++)
				ReleaseRt(_beauties[i]);
			_beauties.Clear();
		}

		static void ReleaseRt(RenderTexture rt) {
			if (rt == null) return;
			rt.Release();
			UnityEngine.Object.DestroyImmediate(rt);
		}

		public static int ActiveViewCameraCount() => CountActiveViewCameras();

		static UserCameras_MGR.CryptomatteViewCaptureRestore _viewCaptureRestore;
		static int[] _pushedSlots;
		static int _lastArmedSlotCount;

		public static int LastArmedSlotCount => _lastArmedSlotCount;
		public static int ArmedPushCount =>
			_pushedSlots != null && _pushedSlots.Length > 0 ? _pushedSlots.Length : 0;
		public static bool IsHoldingViewCameras => _viewCaptureRestore != null || _pushedSlots != null;

		public static int[] ArmedViewCameraSlots() {
			if (_armSliced && _pushedSlots != null && _pushedSlots.Length > 0) {
				int ix = Mathf.Clamp(_armSlice, 0, _pushedSlots.Length - 1);
				return new[] { _pushedSlots[ix] };
			}
			if (_pushedSlots != null && _pushedSlots.Length > 0) return _pushedSlots;
			return CaptureViewCameraSlots();
		}

		/// <summary>
		/// View-camera slots for cryptomatte: the Multi View slider (traditional columns
		/// and Multi View Z) plus any extra POVs already on. Does not scan scene Cameras.
		/// </summary>
		public static int[] CaptureViewCameraSlots() {
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return new[] { 0 };
			int n = CaptureSlotCount(mgr);
			var slots = new List<int>();
			for (int i = 0; i < n; i++) {
				if (mgr.GetViewCamera(i) != null) slots.Add(i);
			}
			if (slots.Count == 0) slots.Add(0);
			return slots.ToArray();
		}

		static int CaptureSlotCount(UserCameras_MGR mgr) {
			int cap = Mathf.Min(mgr.GetViewCameraCount(), MaxCameras);
			if (cap <= 0) return 1;
			int n = 1;
			var ribbon = MultiView_Ribbon_UI.instance;
			int wanted = ribbon != null
				? Mathf.Max(ribbon.WantedNumViewCameras, ribbon.CaptureNumViewCameras())
				: 0;
			if (wanted > n) n = wanted;
			int live = mgr.numActiveViewCameras();
			if (live > n) n = live;
			int highestOn = -1;
			for (int i = 0; i < cap; i++) {
				View_UserCamera view = mgr.GetViewCamera(i);
				if (view != null && view.gameObject.activeSelf) highestOn = i;
			}
			if (highestOn + 1 > n) n = highestOn + 1;
			var gen = Art2D_IconsUI_List.instance?._mainSelectedIcon?._genData;
			if (gen?.povInfos?.povs != null) {
				int povs = CountEnabledPovs(gen.povInfos.povs);
				if (povs > n) n = povs;
			}
			IReadOnlyList<CameraPovInfo> before = mgr.PovInfosBeforeEditMode;
			if (mgr.HasParkedViewCameras()) {
				int parked = CountEnabledPovs(before);
				if (parked > n) n = parked;
			}
			return Mathf.Clamp(n, 1, cap);
		}

		static int[] LiveCaptureSlots(UserCameras_MGR mgr, int[] slots) {
			var live = new List<int>();
			if (mgr == null || slots == null) return live.ToArray();
			for (int s = 0; s < slots.Length; s++) {
				int i = slots[s];
				if (!mgr.TryEnsureViewCameraLive(i)) continue;
				if (!SlotHasDepthCam(mgr, i)) continue;
				live.Add(i);
			}
			return live.ToArray();
		}

		static void EnsureCaptureViewCamerasEnabled() {
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return;
			int want = CaptureSlotCount(mgr);
			mgr.EnableExactly_N_ViewCameras(want);
			mgr.EnsureEnabledViewCamerasInLiveHierarchy();
		}

		public static bool TryPushCaptureViewCameras() {
			_viewCaptureRestore = null;
			EnsureCaptureViewCamerasEnabled();
			int[] slots = CaptureViewCameraSlots();
			_pushedSlots = slots;
			_lastArmedSlotCount = slots != null ? slots.Length : 0;
			if (slots == null || slots.Length == 0) {
				_pushedSlots = null;
				_lastArmedSlotCount = 0;
				return false;
			}
			if (UserCameras_MGR.instance == null) return true;
			if (!UserCameras_MGR.instance.TryBeginCryptomatteViewCapture(slots, out _viewCaptureRestore)) {
				_pushedSlots = null;
				_lastArmedSlotCount = 0;
				_viewCaptureRestore = null;
				return false;
			}
			int[] live = LiveCaptureSlots(UserCameras_MGR.instance, slots);
			if (live.Length == 0) {
				PopCaptureViewCameras();
				return false;
			}
			_pushedSlots = live;
			_lastArmedSlotCount = live.Length;
			return true;
		}

		public static void PopCaptureViewCameras() {
			if (UserCameras_MGR.instance == null) {
				_viewCaptureRestore = null;
				_pushedSlots = null;
				return;
			}
			UserCameras_MGR.instance?.EndCryptomatteViewCapture(_viewCaptureRestore);
			_viewCaptureRestore = null;
			_pushedSlots = null;
		}

		public static int? ManifestCameraToken(int? requested) {
			if (ManifestCameraCount() <= 1) return null;
			if (requested != null) return requested.Value < 0 ? (int?)null : requested;
			if (UserCameras_MGR.instance == null) return 0;
			int ix = UserCameras_MGR.instance.CurrentViewCameraIndex;
			return ix >= 0 ? ix : 0;
		}

		static int ManifestCameraCount() {
			int n = CountActiveViewCameras();
			if (_notes.Count > n) n = _notes.Count;
			if (_lastArmedSlotCount > n) n = _lastArmedSlotCount;
			if (_lastWrittenExrs.Count > n) n = _lastWrittenExrs.Count;
			int[] known = KnownCaptureCameraIndices();
			if (known != null && known.Length > n) n = known.Length;
			return n;
		}

		static int CountActiveViewCameras() {
			if (_pushedSlots != null && _pushedSlots.Length > 0) return _pushedSlots.Length;
			return CaptureViewCameraSlots().Length;
		}

		static bool SlotHasDepthCam(UserCameras_MGR mgr, int i) {
			View_UserCamera view = mgr.GetViewCamera(i);
			return view != null && view.depthCam != null;
		}

		static int CountEnabledPovs(IReadOnlyList<CameraPovInfo> povs) {
			if (povs == null) return 0;
			int n = 0;
			for (int i = 0; i < povs.Count; i++) {
				if (povs[i] != null && povs[i].wasEnabled) n++;
			}
			return n;
		}

		static float[] ReadCombined(byte[] raw, int width, int height) {
			int stride = PixelStride(raw, width, height);
			int count = width * height;
			var combined = new float[count * 4];
			for (int p = 0; p < count; p++) {
				int o = p * stride;
				combined[p * 4] = BitConverter.ToSingle(raw, o);
				combined[p * 4 + 1] = BitConverter.ToSingle(raw, o + 4);
				combined[p * 4 + 2] = BitConverter.ToSingle(raw, o + 8);
				combined[p * 4 + 3] = BitConverter.ToSingle(raw, o + 12);
			}
			return combined;
		}

		static string WriteBeautyPng(string directory, CameraNote note, float[] combined) {
			int srcW = note.width;
			int srcH = note.height;
			if (combined == null || combined.Length != srcW * srcH * 4)
				throw new InvalidOperationException("cryptomatte beauty buffer size");
			int dstW = srcW;
			int dstH = srcH;
			var preview = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
			try {
			var colors = new Color32[dstW * dstH];
			for (int y = 0; y < dstH; y++) {
				int srcY = srcH - 1 - y;
				for (int x = 0; x < dstW; x++) {
					int p = (srcY * srcW + x) * 4;
					byte r = (byte)Mathf.Clamp(combined[p] * 255f, 0f, 255f);
					byte g = (byte)Mathf.Clamp(combined[p + 1] * 255f, 0f, 255f);
					byte b = (byte)Mathf.Clamp(combined[p + 2] * 255f, 0f, 255f);
					colors[y * dstW + x] = new Color32(r, g, b, 255);
				}
			}
			preview.SetPixels32(colors);
			preview.Apply(false, false);
			string path = Path.Combine(directory, "cryptomatte_cam" + note.viewCameraIndex.ToString() + ".png");
			File.WriteAllBytes(path, preview.EncodeToPNG());
			return path;
			} finally {
				UnityEngine.Object.DestroyImmediate(preview);
			}
		}

		static void AlignDepthCameraToViewSlot(Camera depthCamera, int viewCameraIndex) {
			if (depthCamera == null) return;
			float near = depthCamera.nearClipPlane;
			float far = depthCamera.farClipPlane;
			float fov = depthCamera.fieldOfView;
			bool ortho = depthCamera.orthographic;
			float orthoSize = depthCamera.orthographicSize;
			float aspect = depthCamera.aspect;
			depthCamera.ResetWorldToCameraMatrix();
			depthCamera.ResetProjectionMatrix();
			View_UserCamera view = UserCameras_MGR.instance != null
				? UserCameras_MGR.instance.GetViewCamera(viewCameraIndex)
				: null;
			Camera src = view != null ? view.myCamera : null;
			if (src != null)
				depthCamera.worldToCameraMatrix = src.worldToCameraMatrix;
			depthCamera.nearClipPlane = near;
			depthCamera.farClipPlane = far;
			depthCamera.fieldOfView = fov;
			depthCamera.orthographic = ortho;
			depthCamera.orthographicSize = orthoSize;
			depthCamera.aspect = aspect;
			CameraTools.ShiftViewportCenter_ofProjMat(depthCamera, ProjectionCenter());
		}

		static Vector2 ProjectionCenter() {
			// Each cryptomatte EXR is a full-frame matte at contrast-depth size.
			// Traditional multi-view column centers would shove extra cameras off that square RT.
			return new Vector2(0.5f, 0.5f);
		}

		public static void FocusArmSliceCamera(int slot) {
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return;
			mgr.TrySetCurrentViewCameraIndex(slot);
			Update_callbacks_MGR.cameraParams?.Invoke();
		}

		static Material Mat() {
			if (_mat != null) return _mat;
			Shader shader = Resources.Load<Shader>("CryptomatteId");
			if (shader == null)
				shader = Shader.Find("Hidden/SPZ/CryptomatteId");
			if (shader == null || shader.name == "Hidden/InternalErrorShader" || !shader.isSupported) return null;
			_mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
			return _mat;
		}
	}
}
