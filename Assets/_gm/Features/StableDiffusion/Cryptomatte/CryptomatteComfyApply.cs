using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace spz {

	/// <summary>
	/// Spec spz-cryptomatte R11/R12: GEN ART with a Cryptomatte ControlNet tap posts Comfy
	/// (converter → CryptoFluxControlNet packs → Union on merged depth). Not Forge RGB.
	/// </summary>
	public static class CryptomatteComfyApply {

		public const string PrefOrigin = "SpzComfyPromptOrigin";
		public const string PrefCryptoModel = "SpzCryptoFluxModelPath";
		public const string DefaultOrigin = "http://127.0.0.1:8188";

		public static string PromptOrigin {
			get {
				string saved = PlayerPrefs.GetString(PrefOrigin, "");
				if (!string.IsNullOrEmpty(saved)) return saved.Trim().TrimEnd('/');
				return DefaultOrigin;
			}
		}

		public static bool HasSlotIntent(SD_GenRequestArgs_byproducts intermediates) {
			return intermediates?.cryptomatteSlots != null && intermediates.cryptomatteSlots.Count > 0;
		}

		/// <summary>
		/// Gen Art never posts Comfy. Cryptomatte what-to-send rides Forge alwayson like CustomFile.
		/// </summary>
		public static bool ShouldApply(SD_GenRequestArgs_byproducts intermediates) {
			return false;
		}

		public static string MissingExrMessage(SD_GenRequestArgs_byproducts intermediates) {
			if (!ShouldApply(intermediates)) return null;
			if (!HasSlotIntent(intermediates)) return null;
			return "Cryptomatte ControlNet is on, but no EXR is on disk. Arm Capture and Write EXR first.";
		}

		public static bool OriginLooksLikeForgeWebui(string origin) {
			if (string.IsNullOrEmpty(origin)) return false;
			return origin.IndexOf(":7860", StringComparison.Ordinal) >= 0;
		}

		public static string SanitizeCryptoModelPath(string modelPath) {
			if (string.IsNullOrEmpty(modelPath)) return "";
			string p = modelPath.Trim();
			if (string.Equals(p, "none", StringComparison.OrdinalIgnoreCase)) return "";
			string low = p.Replace('\\', '/').ToLowerInvariant();
			string file = Path.GetFileName(low);
			if (file.EndsWith(".pth", StringComparison.Ordinal)
			    || file.Contains("control_v1")
			    || file.Contains("fun-control")
			    || file.Contains("union-pro")
			    || file.Contains("t2iadapter")
			    || (low.Contains("/controlnet/") && (file.Contains("union") || file.Contains("canny") || file.Contains("depth"))))
				return "";
			return p;
		}

		public static string ComfyCheckpointName(string selectedModelName) {
			if (string.IsNullOrEmpty(selectedModelName)) return "";
			return Path.GetFileName(selectedModelName.Replace('\\', '/'));
		}

		public static int AlignLatent(int px) {
			int v = Mathf.Max(64, px);
			return (v / 16) * 16;
		}

		public static string ComfyUploadedImageWidget(JObject jo) {
			if (jo == null) return null;
			string name = jo.Value<string>("name");
			if (string.IsNullOrEmpty(name)) return null;
			string sub = jo.Value<string>("subfolder");
			if (string.IsNullOrEmpty(sub)) return name;
			sub = sub.Replace('\\', '/').Trim('/');
			return string.IsNullOrEmpty(sub) ? name : sub + "/" + name;
		}

		public static string DescribePromptFailure(JObject jo) {
			if (jo == null) return "Comfy /prompt returned empty JSON.";
			var err = jo["error"];
			if (err != null && err.Type != JTokenType.Null)
				return "Comfy /prompt error: " + err.ToString(Formatting.None);
			var ne = jo["node_errors"] as JObject;
			if (ne != null && ne.HasValues)
				return "Comfy /prompt node_errors: " + ne.ToString(Formatting.None);
			return null;
		}

		public static string ResolveCryptoModelPath(string fromSlot) {
			string s = SanitizeCryptoModelPath(fromSlot);
			if (!string.IsNullOrEmpty(s)) return s;
			string saved = "";
			try { saved = PlayerPrefs.GetString(PrefCryptoModel, ""); } catch { /* */ }
			return SanitizeCryptoModelPath(saved);
		}

		public static JObject BuildApiPrompt(
			IReadOnlyList<string> exrPaths,
			string prompt,
			string negative,
			string ckptName,
			string cryptoModelPath,
			int width,
			int height,
			int steps,
			int seed,
			float cryptoStrength,
			float cryptoStart,
			float cryptoEnd,
			string depthImageName,
			float denoise = 1f,
			string initImageName = null) {
			var graph = new JObject();
			var exrs = new List<string>();
			if (exrPaths != null) {
				for (int i = 0; i < exrPaths.Count && exrs.Count < CryptomatteSlotRoute.MaxPacksOnOneNode; i++) {
					if (!string.IsNullOrEmpty(exrPaths[i])) exrs.Add(exrPaths[i]);
				}
			}

			graph["10"] = JObject.FromObject(new {
				class_type = "CryptomatteCheckpointOnGpu",
				inputs = new { ckpt_name = ckptName ?? "", device = "cuda:0" },
			});
			graph["13"] = JObject.Parse(@"{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":"
				+ JsonConvert.SerializeObject(prompt ?? "") + @",""clip"":[""10"",1]}}");
			graph["14"] = JObject.Parse(@"{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":"
				+ JsonConvert.SerializeObject(negative ?? "") + @",""clip"":[""10"",1]}}");
			graph["15"] = JObject.Parse(@"{""class_type"":""FluxGuidance"",""inputs"":{""guidance"":3.5,""conditioning"":[""13"",0]}}");

			string firstConv = null;
			for (int i = 0; i < exrs.Count; i++) {
				string id = i == 0 ? "2" : (100 + i).ToString();
				if (i == 0) firstConv = id;
				graph[id] = new JObject {
					["class_type"] = "CryptomatteConverter",
					["inputs"] = new JObject {
						["exr_path"] = exrs[i],
						["layer_mode"] = "object",
						["L"] = 3,
						["id_normalize"] = "uint32_to_unit",
						["debug_preview"] = false,
						["save_npy"] = false,
						["npy_prefix"] = "spz_pack",
						["exr_file"] = "",
					},
				};
			}

			if (firstConv != null) {
			var cnInputs = new JObject {
				["positive"] = new JArray("15", 0),
				["negative"] = new JArray("14", 0),
				["crypto_c6"] = new JArray(firstConv, 2),
				["exr_path"] = "",
				["model_path"] = cryptoModelPath ?? "",
				["dtype"] = "bfloat16",
				["strength"] = cryptoStrength,
				["start_percent"] = cryptoStart,
				["end_percent"] = cryptoEnd,
				["layer_mode"] = "object",
				["L"] = 3,
				["id_normalize"] = "uint32_to_unit",
				["exr_file"] = "",
				["manifest_hint"] = new JArray(firstConv, 3),
			};
			for (int i = 1; i < exrs.Count; i++) {
				string id = (100 + i).ToString();
				cnInputs["crypto_c6_" + (i + 1)] = new JArray(id, 2);
				cnInputs["manifest_hint_" + (i + 1)] = new JArray(id, 3);
			}
			cnInputs["preflight_only"] = false;
			graph["1"] = new JObject { ["class_type"] = "CryptoFluxControlNet", ["inputs"] = cnInputs };
			}

			bool unionDepth = !string.IsNullOrEmpty(depthImageName);
			if (unionDepth) {
				graph["30"] = new JObject {
					["class_type"] = "LoadImage",
					["inputs"] = new JObject { ["image"] = depthImageName },
				};
				graph["18"] = JObject.Parse(@"{""class_type"":""ControlNetLoader"",""inputs"":{""control_net_name"":""FLUX.1-dev-ControlNet-Union-Pro.safetensors""}}");
				graph["19"] = new JObject {
					["class_type"] = "FluxUnionControlNetApply",
					["inputs"] = new JObject {
						["conditioning"] = firstConv != null ? new JArray("1", 0) : new JArray("15", 0),
						["control_net"] = new JArray("18", 0),
						["image"] = new JArray("30", 0),
						["union_controlnet_type"] = "depth",
						["strength"] = 0.85f,
						["start_percent"] = 0f,
						["end_percent"] = 1f,
						["vae"] = new JArray("10", 2),
					},
				};
			}

			bool useInit = !string.IsNullOrEmpty(initImageName);
			if (useInit) {
				graph["31"] = new JObject {
					["class_type"] = "LoadImage",
					["inputs"] = new JObject { ["image"] = initImageName },
				};
				graph["32"] = JObject.Parse(
					@"{""class_type"":""VAEEncode"",""inputs"":{""pixels"":[""31"",0],""vae"":[""10"",2]}}");
			} else {
			graph["20"] = new JObject {
				["class_type"] = "EmptySD3LatentImage",
				["inputs"] = new JObject {
					["width"] = AlignLatent(width),
					["height"] = AlignLatent(height),
					["batch_size"] = 1,
				},
			};
			}
			JArray kPos = unionDepth ? new JArray("19", 0)
				: firstConv != null ? new JArray("1", 0) : new JArray("15", 0);
			JArray kNeg = firstConv != null ? new JArray("1", 1) : new JArray("14", 0);
			graph["22"] = new JObject {
				["class_type"] = "KSampler",
				["inputs"] = new JObject {
					["seed"] = seed,
					["steps"] = Mathf.Max(1, steps),
					["cfg"] = 1.0f,
					["sampler_name"] = "euler",
					["scheduler"] = "simple",
					["denoise"] = Mathf.Clamp(denoise, 0.01f, 1f),
					["model"] = new JArray("10", 0),
					["positive"] = kPos,
					["negative"] = kNeg,
					["latent_image"] = useInit ? new JArray("32", 0) : new JArray("20", 0),
				},
			};
			graph["23"] = JObject.Parse(@"{""class_type"":""VAEDecode"",""inputs"":{""samples"":[""22"",0],""vae"":[""10"",2]}}");
			graph["24"] = JObject.Parse(@"{""class_type"":""SaveImage"",""inputs"":{""filename_prefix"":""spz_crypto_union"",""images"":[""23"",0]}}");
			return graph;
		}

		public static IEnumerator CoGenerate(
			SD_txt2img_payload t2i,
			SD_img2img_payload i2i,
			SD_GenRequestArgs_byproducts intermediates,
			Action<SD_txt2imgResponse> onOk,
			Action<string> onFail) {
			if (OriginLooksLikeForgeWebui(PromptOrigin)) {
				onFail?.Invoke("Cryptomatte apply uses Comfy (default http://127.0.0.1:8188), not Forge :7860.");
				yield break;
			}
			var exrs = CollectExrs(intermediates);
			if (exrs.Count == 0) {
				onFail?.Invoke(MissingExrMessage(intermediates) ?? "Cryptomatte EXR missing.");
				yield break;
			}
			string ckpt = "";
			try { ckpt = ComfyCheckpointName(SD_InputPanel_UI.instance?.models?.selectedModel_name ?? ""); } catch { /* */ }
			if (string.IsNullOrEmpty(ckpt)) {
				onFail?.Invoke("Cryptomatte Comfy apply needs a checkpoint filename (Comfy models folder).");
				yield break;
			}
			EnsureDepthTex(intermediates);
			if (intermediates == null || intermediates.depth_disposableTex == null) {
				onFail?.Invoke("Cryptomatte Union needs merged depth (GetDisposable_DepthTexture).");
				yield break;
			}
			string depthName = null;
			string err = null;
			yield return CoUploadPng(intermediates.depth_disposableTex, n => depthName = n, e => err = e);
			if (!string.IsNullOrEmpty(err) || string.IsNullOrEmpty(depthName)) {
				onFail?.Invoke(err ?? "Comfy depth upload returned no name.");
				yield break;
			}

			int w = t2i != null ? t2i.width : (i2i != null ? i2i.width : 512);
			int h = t2i != null ? t2i.height : (i2i != null ? i2i.height : 512);
			int steps = t2i != null ? t2i.steps : (i2i != null ? i2i.steps : 20);
			int seed = t2i != null ? t2i.seed : (i2i != null ? i2i.seed : 1);
			string prompt = t2i != null ? t2i.prompt : i2i?.prompt;
			string neg = t2i != null ? t2i.negative_prompt : i2i?.negative_prompt;
			if (intermediates.cryptomatteSlots == null || intermediates.cryptomatteSlots.Count == 0) {
				onFail?.Invoke("Cryptomatte slot route is empty.");
				yield break;
			}
			CryptomatteSlotRoute first = intermediates.cryptomatteSlots[0];
			float strength = first.strength;
			float start = first.startPercent;
			float end = first.endPercent;
			string modelPath = ResolveCryptoModelPath(first.modelPath);
			if (string.IsNullOrEmpty(modelPath)) {
				onFail?.Invoke("Cryptomatte Comfy apply needs a CryptoFlux ControlNet folder (not Union or Forge RGB).");
				yield break;
			}

			string initName = null;
			float denoise = 1f;
			if (i2i != null && i2i.init_images != null && i2i.init_images.Length > 0
			    && !string.IsNullOrEmpty(i2i.init_images[0])) {
				denoise = i2i.denoising_strength;
				string initErr = null;
				yield return CoUploadB64Png(i2i.init_images[0], "spz_crypto_init.png",
					n => initName = n, e => initErr = e);
				if (!string.IsNullOrEmpty(initErr) || string.IsNullOrEmpty(initName)) {
					onFail?.Invoke(initErr ?? "Comfy img2img init upload returned no name.");
					yield break;
				}
			}

			JObject graph = BuildApiPrompt(exrs, prompt, neg, ckpt, modelPath, w, h, steps, seed, strength, start, end, depthName, denoise, initName);
			string promptId = null;
			string postErr = null;
			yield return CoPostPrompt(graph, id => promptId = id, e => postErr = e);
			if (!string.IsNullOrEmpty(postErr) || string.IsNullOrEmpty(promptId)) {
				onFail?.Invoke(postErr ?? "Comfy /prompt returned no prompt_id.");
				yield break;
			}

			string b64 = null;
			string waitErr = null;
			yield return CoWaitImage(promptId, img => b64 = img, e => waitErr = e);
			if (!string.IsNullOrEmpty(waitErr) || string.IsNullOrEmpty(b64)) {
				onFail?.Invoke(waitErr ?? "Comfy history had no image.");
				yield break;
			}
			onOk?.Invoke(new SD_txt2imgResponse { images = new[] { b64 } });
		}

		public static List<string> CollectExrs(SD_GenRequestArgs_byproducts intermediates) {
			var list = new List<string>();
			if (intermediates?.cryptomatteSlots == null) return list;
			for (int i = 0; i < intermediates.cryptomatteSlots.Count; i++) {
				var s = intermediates.cryptomatteSlots[i];
				if (s?.exrFiles == null) continue;
				for (int e = 0; e < s.exrFiles.Length; e++) {
					string p = s.exrFiles[e];
					if (!string.IsNullOrEmpty(p) && File.Exists(p) && !list.Contains(p))
						list.Add(p);
				}
			}
			list.Sort((a, b) => {
				int ia = CryptomatteCapture.ViewCameraIndexFromExrPath(a);
				int ib = CryptomatteCapture.ViewCameraIndexFromExrPath(b);
				int c = ia.CompareTo(ib);
				return c != 0 ? c : string.CompareOrdinal(a, b);
			});
			if (list.Count > CryptomatteSlotRoute.MaxPacksOnOneNode)
				list.RemoveRange(CryptomatteSlotRoute.MaxPacksOnOneNode, list.Count - CryptomatteSlotRoute.MaxPacksOnOneNode);
			return list;
		}

		public static void EnsureDepthTex(SD_GenRequestArgs_byproducts intermediates) {
			if (intermediates == null || intermediates.depth_disposableTex != null) return;
			var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
			if (cams == null) return;
			intermediates.depth_disposableTex = cams.GetDisposable_DepthTexture();
		}

		public static IEnumerator CoInterrupt() {
			if (OriginLooksLikeForgeWebui(PromptOrigin)) yield break;
			byte[] raw = Encoding.UTF8.GetBytes("{}");
			using (var req = new UnityWebRequest(PromptOrigin + "/interrupt", "POST")) {
				req.uploadHandler = new UploadHandlerRaw(raw);
				req.downloadHandler = new DownloadHandlerBuffer();
				req.SetRequestHeader("Content-Type", "application/json");
				yield return req.SendWebRequest();
			}
		}

		static IEnumerator CoPostPrompt(JObject graph, Action<string> onId, Action<string> onErr) {
			var body = new JObject { ["prompt"] = graph, ["client_id"] = "stableprojectorz" };
			byte[] raw = Encoding.UTF8.GetBytes(body.ToString(Formatting.None));
			using (var req = new UnityWebRequest(PromptOrigin + "/prompt", "POST")) {
				req.uploadHandler = new UploadHandlerRaw(raw);
				req.downloadHandler = new DownloadHandlerBuffer();
				req.SetRequestHeader("Content-Type", "application/json");
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) {
					onErr?.Invoke("Comfy /prompt failed: " + req.error + " " + req.downloadHandler.text);
					yield break;
				}
				try {
					var jo = JObject.Parse(req.downloadHandler.text);
					string fail = DescribePromptFailure(jo);
					if (!string.IsNullOrEmpty(fail)) {
						onErr?.Invoke(fail);
						yield break;
					}
					string id = jo.Value<string>("prompt_id");
					if (string.IsNullOrEmpty(id)) {
						onErr?.Invoke("Comfy /prompt returned no prompt_id.");
						yield break;
					}
					onId?.Invoke(id);
				} catch (Exception ex) {
					onErr?.Invoke(ex.Message);
				}
			}
		}

		static IEnumerator CoWaitImage(string promptId, Action<string> onB64, Action<string> onErr) {
			float t = 0f;
			while (t < 300f) {
				using (var req = UnityWebRequest.Get(PromptOrigin + "/history/" + promptId)) {
					yield return req.SendWebRequest();
					if (req.result == UnityWebRequest.Result.Success) {
						JObject root = null;
						try { root = JObject.Parse(req.downloadHandler.text ?? "{}"); }
						catch (Exception) { root = null; }
						if (root == null) {
							yield return new WaitForSeconds(1.2f);
							t += 1.2f;
							continue;
						}
						var job = root[promptId] as JObject;
						var status = job?["status"] as JObject;
						if (status != null && status.Value<string>("status_str") == "error") {
							onErr?.Invoke("Comfy job error: " + status.ToString(Formatting.None));
							yield break;
						}
						var outputs = job?["outputs"] as JObject;
						JToken images = outputs?["24"]?["images"];
						if (images == null && outputs != null) {
							foreach (var prop in outputs.Properties()) {
								var cand = prop.Value?["images"];
								if (cand is JArray) { images = cand; break; }
							}
						}
						bool completed = status != null && status.Value<bool?>("completed") == true;
						if (images is JArray arr && arr.Count > 0) {
							var im = arr[0] as JObject;
							string fn = im?.Value<string>("filename");
							string sub = im?.Value<string>("subfolder") ?? "";
							string typ = im?.Value<string>("type") ?? "output";
							if (!string.IsNullOrEmpty(fn)) {
								string url = PromptOrigin + "/view?filename=" + UnityWebRequest.EscapeURL(fn)
									+ "&subfolder=" + UnityWebRequest.EscapeURL(sub) + "&type=" + UnityWebRequest.EscapeURL(typ);
								using (var imgReq = UnityWebRequest.Get(url)) {
									yield return imgReq.SendWebRequest();
									if (imgReq.result != UnityWebRequest.Result.Success
									    || imgReq.downloadHandler == null
									    || imgReq.downloadHandler.data == null
									    || imgReq.downloadHandler.data.Length == 0) {
										onErr?.Invoke("Comfy /view failed: " + (imgReq.error ?? "empty image"));
										yield break;
									}
									onB64?.Invoke(Convert.ToBase64String(imgReq.downloadHandler.data));
									yield break;
								}
							}
						}
						if (completed) {
							onErr?.Invoke("Comfy job completed with no SaveImage output.");
							yield break;
						}
					}
				}
				yield return new WaitForSeconds(1.2f);
				t += 1.2f;
			}
			onErr?.Invoke("Comfy history timed out.");
		}

		static IEnumerator CoUploadB64Png(string b64, string fileName, Action<string> onName, Action<string> onErr) {
			if (string.IsNullOrEmpty(b64)) {
				onErr?.Invoke("Cryptomatte img2img init image is empty.");
				yield break;
			}
			int comma = b64.IndexOf(',');
			if (comma >= 0 && b64.IndexOf("base64", StringComparison.OrdinalIgnoreCase) >= 0)
				b64 = b64.Substring(comma + 1);
			byte[] raw;
			try { raw = Convert.FromBase64String(b64); }
			catch (Exception ex) {
				onErr?.Invoke("Cryptomatte img2img init is not base64: " + ex.Message);
				yield break;
			}
			if (raw == null || raw.Length == 0) {
				onErr?.Invoke("Cryptomatte img2img init decoded to empty bytes.");
				yield break;
			}
			var form = new WWWForm();
			form.AddBinaryData("image", raw, fileName ?? "spz_crypto_init.png", "image/png");
			form.AddField("overwrite", "true");
			using (var req = UnityWebRequest.Post(PromptOrigin + "/upload/image", form)) {
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) {
					onErr?.Invoke("Comfy init upload failed (" + PromptOrigin + "/upload/image): " + req.error);
					yield break;
				}
				try {
					var jo = JObject.Parse(req.downloadHandler.text);
					onName?.Invoke(ComfyUploadedImageWidget(jo));
				} catch (Exception ex) {
					onErr?.Invoke(ex.Message);
				}
			}
		}

		static IEnumerator CoUploadPng(Texture2D tex, Action<string> onName, Action<string> onErr) {
			if (tex == null) {
				onErr?.Invoke("Cryptomatte Union depth texture is null.");
				yield break;
			}
			byte[] png;
			try { png = tex.EncodeToPNG(); }
			catch (Exception ex) {
				onErr?.Invoke("Cryptomatte Union depth encode failed: " + ex.Message);
				yield break;
			}
			if (png == null || png.Length == 0) {
				onErr?.Invoke("Cryptomatte Union depth encode produced no PNG.");
				yield break;
			}
			string path = Path.Combine(Application.persistentDataPath, "Cryptomatte", "spz_union_depth.png");
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllBytes(path, png);
			var form = new WWWForm();
			form.AddBinaryData("image", png, "spz_union_depth.png", "image/png");
			form.AddField("overwrite", "true");
			using (var req = UnityWebRequest.Post(PromptOrigin + "/upload/image", form)) {
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) {
					onErr?.Invoke("Comfy depth upload failed (" + PromptOrigin + "/upload/image): " + req.error);
					yield break;
				}
				try {
					var jo = JObject.Parse(req.downloadHandler.text);
					onName?.Invoke(ComfyUploadedImageWidget(jo));
				} catch (Exception ex) {
					onErr?.Invoke(ex.Message);
				}
			}
		}
	}
}
