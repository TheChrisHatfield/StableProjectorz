using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Threading;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;

namespace spz {

	/// <summary>
	/// HTTP REST API server that provides REST endpoints for web/remote clients.
	/// Maps REST endpoints to existing JSON-RPC methods for consistency.
	/// </summary>
	public class Addon_HttpServer : MonoBehaviour {
		public static Addon_HttpServer instance { get; private set; }
		
		private HttpListener _listener;
		private Thread _listenerThread;
		private volatile bool _isRunning = false; // Volatile for thread safety
		private int _port = 5557;
		bool _quitShutdownDone;
		
		// Thread-safe queue for commands from background thread to main thread
		private ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
		
		// Dictionary to store pending responses by request ID
		private ConcurrentDictionary<string, JObject> _pendingResponses = new ConcurrentDictionary<string, JObject>();
		
		// CORS configuration
		[SerializeField] bool _enableCors = true;
		[SerializeField] string _allowedOrigins = "*"; // Comma-separated list or "*" for all
		
		void Awake() {
			if (instance != null) { DestroyImmediate(this); return; }
			instance = this;
		}
		
		void Start() {
			// When Python FastAPI server is enabled (the default/recommended path),
			// do NOT start this legacy C# HTTP server - they both use the same port
			// and the port-freeing logic would kill the game's own process.
			if (Addon_MGR.instance == null) {
				UnityEngine.Debug.Log("[Addon_HttpServer] Addon_MGR not ready — skipping legacy C# HTTP server (honor enable flag once MGR exists).");
				return;
			}
			if (Addon_MGR.instance.IsHttpServerEnabled()) {
				UnityEngine.Debug.Log("[Addon_HttpServer] Skipping start: Python FastAPI server is enabled on same port. This legacy C# HTTP server is not needed.");
				return;
			}
			if (!Addon_MGR.instance.IsCSharpHttpServerEnabled()) {
				UnityEngine.Debug.Log("[Addon_HttpServer] Skipping start: legacy C# HTTP server disabled (_enableCSharpHttpServer=false).");
				return;
			}
			_port = Addon_MGR.instance.GetHttpServerPort();
			
			StartServer();
		}
		
		void Update() {
			// Process queued commands on main thread
			int processed = 0;
			while (processed < 10 && _mainThreadQueue.TryDequeue(out Action action)) {
				action?.Invoke();
				processed++;
			}
		}
		
		/// <summary>
		/// Starts the HTTP listener on a background thread
		/// </summary>
		void StartServer() {
			if (_isRunning) return;
			
			try {
				_listener = new HttpListener();
				_listener.Prefixes.Add($"http://localhost:{_port}/");
				_listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
				_listener.Start();
				_isRunning = true;
				
				_listenerThread = new Thread(ListenForRequests) {
					IsBackground = true
				};
				_listenerThread.Start();
				
				UnityEngine.Debug.Log($"[Addon_HttpServer] Started HTTP server on port {_port}");
			}
			catch (Exception e) {
				UnityEngine.Debug.LogError($"[Addon_HttpServer] Failed to start server: {e.Message}");
				// Start() may have bound the port before the accept thread failed. Dropping the
				// reference without Close() keeps :5557 held for the session — addons/REST cannot
				// reconnect and the next launch reports address already in use.
				_isRunning = false;
				try { _listener?.Stop(); } catch { }
				try { _listener?.Close(); } catch { }
				_listener = null;
				_listenerThread = null;
			}
		}
		
		/// <summary>
		/// Stops the HTTP server
		/// </summary>
		void StopServer() {
			if (!_isRunning) return;
			
			_isRunning = false;
			_listener?.Stop();
			_listener?.Close();
			
			UnityEngine.Debug.Log("[Addon_HttpServer] HTTP server stopped");
		}
		
		/// <summary>Stops legacy C# HTTP listener and joins its thread. Idempotent.</summary>
		public void ShutdownForQuit() {
			if (_quitShutdownDone)
				return;
			_quitShutdownDone = true;
			StopServer();
			if (_listenerThread != null && _listenerThread.IsAlive) {
				// Keep quit path responsive: do not block app close waiting on listener unwind.
				_listenerThread.Join(100);
				if (_listenerThread.IsAlive)
					UnityEngine.Debug.LogWarning("[Addon_HttpServer] Listener thread did not terminate within timeout (quit).");
			}
			_pendingResponses?.Clear();
			while (_mainThreadQueue.TryDequeue(out _)) { }
		}

		void OnDestroy() {
			ShutdownForQuit();
		}
		
		/// <summary>
		/// Background thread loop that handles HTTP requests
		/// </summary>
		void ListenForRequests() {
			while (_isRunning) {
				try {
					HttpListenerContext context = _listener.GetContext();
					ThreadPool.QueueUserWorkItem((state) => {
						try {
							HandleRequest(context);
						}
						catch (Exception e) {
							UnityEngine.Debug.LogError($"[Addon_HttpServer] Error handling request: {e.Message}");
						}
					});
				}
				catch (Exception e) {
					if (_isRunning) {
						UnityEngine.Debug.LogError($"[Addon_HttpServer] Error in listener: {e.Message}");
					}
				}
			}
		}
		
		/// <summary>
		/// Handles a single HTTP request
		/// </summary>
		void HandleRequest(HttpListenerContext context) {
			HttpListenerRequest request = context.Request;
			HttpListenerResponse response = context.Response;
			
			// Handle CORS preflight
			if (request.HttpMethod == "OPTIONS") {
				HandleCorsPreflight(response);
				response.Close();
				return;
			}
			
			// Add CORS headers
			if (_enableCors) {
				AddCorsHeaders(response);
			}
			
			// Route request
			try {
				string path = request.Url.AbsolutePath;
				string method = request.HttpMethod;
				
				JObject result = RouteRequest(method, path, request, response);
				
				// Send response
				if (result != null) {
					// Check if result has status code
					int statusCode = 200;
					if (result["status"] != null) {
						statusCode = result["status"].ToObject<int>();
						result.Remove("status");
					}
					
					string json = JsonConvert.SerializeObject(result);
					byte[] buffer = Encoding.UTF8.GetBytes(json);
					
					response.ContentType = "application/json";
					response.ContentLength64 = buffer.Length;
					response.StatusCode = statusCode;
					
					response.OutputStream.Write(buffer, 0, buffer.Length);
				}
			}
			catch (Exception e) {
				UnityEngine.Debug.LogError($"[Addon_HttpServer] Error processing request: {e.Message}");
				
				// Send error response
				var errorResponse = new JObject {
					["error"] = new JObject {
						["code"] = 500,
						["message"] = e.Message
					}
				};
				
				string errorJson = JsonConvert.SerializeObject(errorResponse);
				byte[] errorBuffer = Encoding.UTF8.GetBytes(errorJson);
				
				response.ContentType = "application/json";
				response.StatusCode = 500;
				response.ContentLength64 = errorBuffer.Length;
				response.OutputStream.Write(errorBuffer, 0, errorBuffer.Length);
			}
			finally {
				response.Close();
			}
		}
		
		/// <summary>
		/// Routes HTTP requests to appropriate handlers
		/// </summary>
		JObject RouteRequest(string httpMethod, string path, HttpListenerRequest request, HttpListenerResponse response) {
			// Parse path: /api/v1/{resource}/{id?}/{action?}
			string[] pathParts = path.Trim('/').Split('/');
			
			if (pathParts.Length < 3 || pathParts[0] != "api" || pathParts[1] != "v1") {
				response.StatusCode = 404;
				return new JObject { ["error"] = "Not Found", ["status"] = 404 };
			}
			
			string resource = pathParts[2];
			string id = pathParts.Length > 3 ? pathParts[3] : null;
			string action = pathParts.Length > 4 ? pathParts[4] : null;
			
			// Read request body
			JObject body = null;
			if (request.HasEntityBody) {
				using (StreamReader reader = new StreamReader(request.InputStream, request.ContentEncoding)) {
					string bodyText = reader.ReadToEnd();
					if (!string.IsNullOrEmpty(bodyText)) {
						try {
							body = JObject.Parse(bodyText);
						}
						catch {
							// Not JSON, ignore
						}
					}
				}
			}
			
			// Route to handler.
			// Singleton resources (scene/sd/project/background/workflow) take their action from
			// the segment right after the resource (pathParts[3] == id), not pathParts[4] —
			// e.g. GET /api/v1/project/info. Passing 'action' here made every such endpoint dead.
			switch (resource.ToLowerInvariant()) {
				case "cameras":
					return HandleCameraRequest(httpMethod, id, action, body, request);
				case "meshes":
					return HandleMeshRequest(httpMethod, id, action, body, request);
				case "scene":
					return HandleSceneRequest(httpMethod, id, body, request);
				case "sd":
				case "stablediffusion":
					return HandleSDRequest(httpMethod, id, body, request);
				case "projection":
					return HandleProjectionRequest(httpMethod, id, action, body, request);
				case "project":
					return HandleProjectRequest(httpMethod, id, body, request);
				case "controlnet":
					return HandleControlNetRequest(httpMethod, id, action, body, request);
				case "background":
					return HandleBackgroundRequest(httpMethod, id, body, request);
				case "workflow":
					return HandleWorkflowRequest(httpMethod, id, body, request);
				case "export":
					return HandleExportRequest(httpMethod, id, body, request);
				default:
					response.StatusCode = 404;
					return new JObject { ["error"] = $"Resource '{resource}' not found" };
			}
		}
		
		/// <summary>
		/// Handles camera-related requests
		/// </summary>
		JObject HandleCameraRequest(string method, string id, string action, JObject body, HttpListenerRequest request) {
			if (string.IsNullOrEmpty(id)) {
				// GET /api/v1/cameras - Get all cameras
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_all_camera_positions", new JObject()));
				}
				return new JObject { ["error"] = "Camera ID required", ["status"] = 400 };
			}
			
			if (!int.TryParse(id, out int cameraIndex)) {
				return new JObject { ["error"] = $"Invalid camera id: {id}" };
			}
			
			if (string.IsNullOrEmpty(action)) {
				// GET /api/v1/cameras/{id}/position
				if (method == "GET") {
					var pos = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_camera_pos", new JObject {
						["camera_index"] = cameraIndex
					}));
					return pos;
				}
				// POST /api/v1/cameras/{id}/position
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_camera_pos", new JObject {
						["camera_index"] = cameraIndex,
						["x"] = body["x"]?.ToObject<float>() ?? 0f,
						["y"] = body["y"]?.ToObject<float>() ?? 0f,
						["z"] = body["z"]?.ToObject<float>() ?? 0f
					}));
				}
			}
			else if (action == "position") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_camera_pos", new JObject {
						["camera_index"] = cameraIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_camera_pos", new JObject {
						["camera_index"] = cameraIndex,
						["x"] = body["x"]?.ToObject<float>() ?? 0f,
						["y"] = body["y"]?.ToObject<float>() ?? 0f,
						["z"] = body["z"]?.ToObject<float>() ?? 0f
					}));
				}
			}
			else if (action == "rotation") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_camera_rot", new JObject {
						["camera_index"] = cameraIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_camera_rot", new JObject {
						["camera_index"] = cameraIndex,
						["x"] = body["x"]?.ToObject<float>() ?? 0f,
						["y"] = body["y"]?.ToObject<float>() ?? 0f,
						["z"] = body["z"]?.ToObject<float>() ?? 0f,
						["w"] = body["w"]?.ToObject<float>() ?? 1f
					}));
				}
			}
			else if (action == "fov") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_camera_fov", new JObject {
						["camera_index"] = cameraIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_camera_fov", new JObject {
						["camera_index"] = cameraIndex,
						["fov"] = body["fov"]?.ToObject<float>() ?? 60f
					}));
				}
			}
			
			return new JObject { ["error"] = "Invalid action", ["status"] = 400 };
		}
		
		/// <summary>
		/// Handles mesh-related requests
		/// </summary>
		JObject HandleMeshRequest(string method, string id, string action, JObject body, HttpListenerRequest request) {
			if (string.IsNullOrEmpty(id)) {
				// GET /api/v1/meshes - Get all meshes
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_all_mesh_ids", new JObject()));
				}
				return new JObject { ["error"] = "Invalid request" };
			}
			
			// POST /api/v1/meshes/import — DCC bridge headless import (same RPC as the Python server).
			if (id == "import") {
				if (method == "POST" && body?["filepath"] != null) {
					string hostId = body["host_id"]?.ToString()
						?? body["hostId"]?.ToString();
					string albedoPath = body["albedo_filepath"]?.ToString()
						?? body["albedoFilepath"]?.ToString();
					var started = ExecuteJsonRpcSync("spz.cmd.import_3d_model", new JObject {
						["filepath"] = body["filepath"],
						["host_id"] = hostId ?? "",
						["albedo_filepath"] = albedoPath ?? ""
					});
					bool ok = started?["success"]?.ToObject<bool>() ?? false;
					if (!ok) {
						return ConvertToRestResponse(started ?? new JObject());
					}
					// Socket clients defer until Assimp/UDIM finishes (CoRespondWhenImportIdle);
					// HTTP must match, or Blender's Export→SPZ reports success mid-load / after async failure.
					var mh = ModelsHandler_3D.instance;
					if (mh == null) {
						return new JObject { ["success"] = false, ["error"] = "ModelsHandler_3D not ready" };
					}
					float elapsed = 0f;
					while (mh._isImportingModel && elapsed < 1200f) {
						Thread.Sleep(50);
						elapsed += 0.05f;
						mh = ModelsHandler_3D.instance;
					}
					if (mh == null || mh._isImportingModel) {
						return new JObject { ["success"] = false, ["error"] = "import timed out waiting for Assimp/UDIM load" };
					}
					if (!mh._lastImportSucceeded) {
						return new JObject { ["success"] = false, ["error"] = "import failed (Assimp/Init/UDIM)" };
					}
					return ConvertToRestResponse(started);
				}
				return new JObject { ["error"] = "POST with JSON body {\"filepath\": ...} required" };
			}
			
			// POST /api/v1/meshes/batch/position — id is 'batch' here, so this must run before the numeric parse.
			if (id == "batch") {
				string batchAction = action ?? request.QueryString["action"] ?? "position";
				if (method == "POST" && body != null && batchAction == "position") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_mesh_positions", body));
				}
				return new JObject { ["error"] = "Invalid batch request" };
			}
			
			if (!ushort.TryParse(id, out ushort meshId)) {
				return new JObject { ["error"] = $"Invalid mesh id: {id}" };
			}
			
			if (string.IsNullOrEmpty(action)) {
				// GET /api/v1/meshes/{id} - Get mesh info
				if (method == "GET") {
					var info = new JObject();
					var pos = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_mesh_pos", new JObject { ["mesh_id"] = meshId }));
					var rot = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_mesh_rot", new JObject { ["mesh_id"] = meshId }));
					var scale = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_mesh_scale", new JObject { ["mesh_id"] = meshId }));
					info["position"] = pos;
					info["rotation"] = rot;
					info["scale"] = scale;
					return info;
				}
			}
			else if (action == "position") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_mesh_pos", new JObject { ["mesh_id"] = meshId }));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_mesh_pos", new JObject {
						["mesh_id"] = meshId,
						["x"] = body["x"]?.ToObject<float>() ?? 0f,
						["y"] = body["y"]?.ToObject<float>() ?? 0f,
						["z"] = body["z"]?.ToObject<float>() ?? 0f
					}));
				}
			}
			else if (action == "select") {
				if (method == "POST") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.select_mesh", new JObject { ["mesh_id"] = meshId }));
				}
			}
			
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles scene-related requests
		/// </summary>
		JObject HandleSceneRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (action == "info") {
				if (method == "GET") {
					var info = new JObject();
					info["total_meshes"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_total_mesh_count", new JObject()));
					info["selected_meshes"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_selected_mesh_count", new JObject()));
					return info;
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles Stable Diffusion requests
		/// </summary>
		JObject HandleSDRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (action == "generate") {
				if (method == "POST") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.trigger_texture_generation", new JObject()));
				}
			}
			else if (action == "status") {
				if (method == "GET") {
					var status = new JObject();
					status["generating"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.is_generating", new JObject()));
					status["connected"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.is_sd_connected", new JObject()));
					return status;
				}
			}
			else if (action == "prompt") {
				if (method == "GET") {
					var prompt = new JObject();
					prompt["positive"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_positive_prompt", new JObject()));
					prompt["negative"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_negative_prompt", new JObject()));
					return prompt;
				}
				if (method == "POST" && body != null) {
					bool any = false;
					bool ok = true;
					if (body["positive"] != null) {
						any = true;
						var r = ExecuteJsonRpcSync("spz.cmd.set_positive_prompt", new JObject { ["prompt"] = body["positive"] });
						ok &= r["success"]?.ToObject<bool>() ?? (r["error"] == null);
					}
					if (body["negative"] != null) {
						any = true;
						var r = ExecuteJsonRpcSync("spz.cmd.set_negative_prompt", new JObject { ["prompt"] = body["negative"] });
						ok &= r["success"]?.ToObject<bool>() ?? (r["error"] == null);
					}
					if (!any) {
						return new JObject { ["success"] = false, ["error"] = "positive or negative required" };
					}
					return new JObject { ["success"] = ok };
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles projection camera requests
		/// </summary>
		JObject HandleProjectionRequest(string method, string id, string action, JObject body, HttpListenerRequest request) {
			if (string.IsNullOrEmpty(id)) {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_projection_camera_count", new JObject()));
				}
				return new JObject { ["error"] = "Camera ID required" };
			}
			
			if (!int.TryParse(id, out int cameraIndex)) {
				return new JObject { ["error"] = $"Invalid projection camera id: {id}" };
			}
			
			if (action == "position") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_projection_camera_pos", new JObject {
						["camera_index"] = cameraIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_projection_camera_pos", new JObject {
						["camera_index"] = cameraIndex,
						["x"] = body["x"]?.ToObject<float>() ?? 0f,
						["y"] = body["y"]?.ToObject<float>() ?? 0f,
						["z"] = body["z"]?.ToObject<float>() ?? 0f
					}));
				}
			}
			
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles project requests
		/// </summary>
		JObject HandleProjectRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (action == "save") {
				if (method == "POST") {
					string filepath = body?["filepath"]?.ToString();
					var started = ExecuteJsonRpcSync("spz.cmd.save_project", new JObject {
						["filepath"] = filepath
					});
					bool armed = started?["success"]?.ToObject<bool>() ?? false;
					if (!armed)
						return ConvertToRestResponse(started ?? new JObject());
					if (!WaitForProjectSaveIdle_offMainThread(timeoutSec: 300f))
						return new JObject { ["success"] = false, ["error"] = "save_project timed out" };
					var helper = Save_MGR.instance?.SaveLoadHelper;
					bool ok = helper != null && helper.LastProjectSaveSucceeded;
					return new JObject {
						["success"] = ok,
						["error"] = ok ? null : "save cancelled or failed"
					};
				}
			}
			else if (action == "load") {
				if (method == "POST") {
					string filepath = body?["filepath"]?.ToString();
					var started = ExecuteJsonRpcSync("spz.cmd.load_project", new JObject {
						["filepath"] = filepath
					});
					bool armed = started?["success"]?.ToObject<bool>() ?? false;
					if (!armed)
						return ConvertToRestResponse(started ?? new JObject());
					if (!WaitForProjectLoadIdle_offMainThread(timeoutSec: 300f))
						return new JObject { ["success"] = false, ["error"] = "load_project timed out" };
					var helper = Save_MGR.instance?.SaveLoadHelper;
					bool ok = helper != null && helper.LastProjectLoadSucceeded;
					return new JObject {
						["success"] = ok,
						["error"] = ok ? null : "load cancelled or failed"
					};
				}
			}
			else if (action == "info") {
				if (method == "GET") {
					// Flat shape matching the Python server — the Blender SPZ GO bridge reads
					// data_dir / data_dir_available / version directly off this object.
					var pathR = ExecuteJsonRpcSync("spz.cmd.get_project_path", new JObject());
					var verR  = ExecuteJsonRpcSync("spz.cmd.get_project_version", new JObject());
					var ddR   = ExecuteJsonRpcSync("spz.cmd.get_project_data_dir", new JObject());
					bool pathOk = pathR?["success"]?.ToObject<bool>() ?? false;
					bool ddOk = (ddR?["success"]?.ToObject<bool>() ?? false)
						&& ddR["data_dir"] != null && ddR["data_dir"].Type != JTokenType.Null
						&& !string.IsNullOrEmpty(ddR["data_dir"].ToString());
					string pendingHost = AddonUI_MGR.SpzGoPendingPullHost;
					return new JObject {
						["path"] = pathOk ? pathR["path"] : null,
						["path_available"] = pathOk,
						["version"] = verR?["version"],
						["data_dir"] = ddOk ? ddR["data_dir"] : null,
						["data_dir_available"] = ddOk,
						["data_dir_is_session"] = ddR?["data_dir_is_session"] ?? false,
						["pending_spz_go_pull"] = string.IsNullOrEmpty(pendingHost) ? null : pendingHost,
						["pending_spz_go_pull_ts"] = AddonUI_MGR.SpzGoPendingPullTs,
					};
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles ControlNet requests
		/// </summary>
		JObject HandleControlNetRequest(string method, string id, string action, JObject body, HttpListenerRequest request) {
			if (string.IsNullOrEmpty(id)) {
				if (method == "GET") {
					var info = new JObject();
					info["total_units"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_controlnet_unit_count", new JObject()));
					info["active_units"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_active_controlnet_unit_count", new JObject()));
					return info;
				}
				return new JObject { ["error"] = "Unit ID required" };
			}
			
			if (!int.TryParse(id, out int unitIndex)) {
				return new JObject { ["error"] = $"Invalid ControlNet unit id: {id}" };
			}
			
			if (action == "enabled") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_controlnet_unit_enabled", new JObject {
						["unit_index"] = unitIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_controlnet_unit_enabled", new JObject {
						["unit_index"] = unitIndex,
						["enabled"] = body["enabled"]?.ToObject<bool>() ?? false
					}));
				}
			}
			else if (action == "weight") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_controlnet_unit_weight", new JObject {
						["unit_index"] = unitIndex
					}));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_controlnet_unit_weight", new JObject {
						["unit_index"] = unitIndex,
						["weight"] = body["weight"]?.ToObject<float>() ?? 1f
					}));
				}
			}
			
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles background/skybox requests
		/// </summary>
		JObject HandleBackgroundRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (action == "color") {
				if (method == "GET") {
					var color = new JObject();
					color["top"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_skybox_top_color", new JObject()));
					color["bottom"] = ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_skybox_bottom_color", new JObject()));
					return color;
				}
				if (method == "POST" && body != null) {
					if (body["is_top"] == null || body["is_top"].Type == JTokenType.Null) {
						return new JObject {
							["success"] = false,
							["error"] = "is_top bool required (omitting it used to fail-open as true)"
						};
					}
					bool isTop;
					try {
						isTop = body["is_top"].ToObject<bool>();
					} catch {
						return new JObject { ["success"] = false, ["error"] = "invalid is_top (boolean)" };
					}
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_skybox_color", new JObject {
						["r"] = body["r"]?.ToObject<float>() ?? 0f,
						["g"] = body["g"]?.ToObject<float>() ?? 0f,
						["b"] = body["b"]?.ToObject<float>() ?? 0f,
						["a"] = body["a"]?.ToObject<float>() ?? 1f,
						["is_top"] = isTop
					}));
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles workflow requests
		/// </summary>
		JObject HandleWorkflowRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (action == "mode") {
				if (method == "GET") {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.get_workflow_mode", new JObject()));
				}
				if (method == "POST" && body != null) {
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.set_workflow_mode", new JObject {
						["mode"] = body["mode"]?.ToString()
					}));
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Handles export requests — same endpoints as the Python server so the Blender
		/// SPZ GO bridge works against either HTTP server on :5557.
		/// </summary>
		JObject HandleExportRequest(string method, string action, JObject body, HttpListenerRequest request) {
			if (method != "POST") {
				return new JObject { ["error"] = "POST required" };
			}
			switch (action) {
				case "3d_with_textures":
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.export_3d_with_textures", new JObject()));
				case "mesh_stream": {
					var streamParams = new JObject {
						["host"] = body?["host"]?.ToString() ?? "127.0.0.1",
						["port"] = body?["port"]?.ToObject<int>() ?? SpzGoMeshStream.DefaultPort,
						["codec"] = body?["codec"]?.ToString() ?? "gzip",
					};
					return ConvertToRestResponse(ExecuteJsonRpcSync("spz.cmd.stream_mesh_to_blender", streamParams));
				}
				case "3d_to_path": {
					if (body?["mesh_filepath"] == null) {
						return new JObject { ["error"] = "JSON body {\"mesh_filepath\": ...} required" };
					}
					string meshFilePath = body["mesh_filepath"].ToString();
					string hostId = body["host_id"]?.ToString()
						?? body["hostId"]?.ToString();
					var started = ExecuteJsonRpcSync("spz.cmd.export_3d_with_textures_to_path", new JObject {
						["mesh_filepath"] = meshFilePath,
						["host_id"] = hostId ?? ""
					});
					bool ok = started?["success"]?.ToObject<bool>() ?? false;
					if (!ok) {
						return ConvertToRestResponse(started ?? new JObject());
					}
					// Socket clients get a deferred response (CoRespondWhenProjectSaveIdle); HTTP must
					// match, or Blender imports the FBX before texture encode finishes.
					if (!WaitForProjectSaveIdle_offMainThread(timeoutSec: 300f)) {
						return new JObject { ["success"] = false, ["error"] = "export to path timed out waiting for texture write" };
					}
					// TCP fails closed when .spz_go_ready is missing after idle (textures bailed). HTTP used
					// to return the original "started" success anyway — DCC bridges then auto-imported a
					// mesh SPZ deliberately did not mark ready.
					if (!Save_MGR.SpzGoExchangeReadyStampExists(meshFilePath)) {
						return new JObject {
							["success"] = false,
							["error"] = "export to path failed (ready stamp missing for DCC auto-import)"
						};
					}
					return ConvertToRestResponse(started);
				}
				case "projection_textures": {
					bool hasQ = request.QueryString["is_dilate"] != null;
					bool hasB = body?["is_dilate"] != null;
					if (!hasQ && !hasB) {
						return new JObject {
							["success"] = false,
							["error"] = "is_dilate bool required (omitting it used to fail-open as true)"
						};
					}
					bool isDilate = true;
					string q = request.QueryString["is_dilate"];
					if (q != null && bool.TryParse(q, out bool qVal)) isDilate = qVal;
					if (body?["is_dilate"] != null) isDilate = body["is_dilate"].ToObject<bool>();
					var started = ExecuteJsonRpcSync("spz.cmd.export_projection_textures", new JObject {
						["is_dilate"] = isDilate
					});
					bool armed = started?["success"]?.ToObject<bool>() ?? false;
					if (!armed)
						return ConvertToRestResponse(started ?? new JObject());
					if (!WaitForProjectSaveIdle_offMainThread(timeoutSec: 300f))
						return new JObject { ["success"] = false, ["error"] = "projection texture export timed out" };
					bool ok = Save_MGR.instance != null && Save_MGR.instance.LastTextureDialogExportSucceeded;
					return new JObject {
						["success"] = ok,
						["error"] = ok ? null : "texture export cancelled or failed"
					};
				}
				case "projection_textures_to_path": {
					if (body?["texture_base_path"] == null) {
						return new JObject {
							["success"] = false,
							["error"] = "JSON body {\"texture_base_path\": ..., \"is_dilate\": bool} required"
						};
					}
					if (body?["is_dilate"] == null) {
						return new JObject {
							["success"] = false,
							["error"] = "is_dilate bool required"
						};
					}
					bool dilatePath;
					try {
						dilatePath = body["is_dilate"].ToObject<bool>();
					} catch {
						return new JObject { ["success"] = false, ["error"] = "invalid is_dilate (boolean)" };
					}
					var started = ExecuteJsonRpcSync("spz.cmd.export_projection_textures_to_path", new JObject {
						["texture_base_path"] = body["texture_base_path"].ToString(),
						["is_dilate"] = dilatePath
					});
					bool armed = started?["success"]?.ToObject<bool>() ?? false;
					if (!armed)
						return ConvertToRestResponse(started ?? new JObject());
					if (!WaitForProjectSaveIdle_offMainThread(timeoutSec: 300f))
						return new JObject { ["success"] = false, ["error"] = "projection texture export timed out" };
					bool ok = Save_MGR.instance != null && Save_MGR.instance.LastTextureDialogExportSucceeded;
					return new JObject {
						["success"] = ok,
						["error"] = ok ? null : "texture export cancelled or failed",
						["texture_base_path"] = body["texture_base_path"].ToString()
					};
				}
				case "view_textures": {
					var started = ExecuteJsonRpcSync("spz.cmd.export_view_textures", new JObject());
					bool armed = started?["success"]?.ToObject<bool>() ?? false;
					if (!armed)
						return ConvertToRestResponse(started ?? new JObject());
					if (!WaitForProjectSaveIdle_offMainThread(timeoutSec: 300f))
						return new JObject { ["success"] = false, ["error"] = "view texture export timed out" };
					bool ok = Save_MGR.instance != null && Save_MGR.instance.LastTextureDialogExportSucceeded;
					return new JObject {
						["success"] = ok,
						["error"] = ok ? null : "texture export cancelled or failed"
					};
				}
			}
			return new JObject { ["error"] = "Invalid action" };
		}
		
		/// <summary>
		/// Blocks the HTTP listener thread until project save/export dialog+write is idle
		/// (<see cref="Save_MGR._isSaving"/> or <see cref="ProjectSaveLoad_Helper.IsProjectSaveInFlight"/>).
		/// Plain field reads — safe off the main thread. Returns false on timeout.
		/// </summary>
		static bool WaitForProjectSaveIdle_offMainThread(float timeoutSec) {
			var sm = Save_MGR.instance;
			float elapsed = 0f;
			const float step = 0.05f;
			while (sm != null && elapsed < timeoutSec) {
				bool busy = sm._isSaving
					|| (sm.SaveLoadHelper != null && sm.SaveLoadHelper.IsProjectSaveInFlight);
				if (!busy)
					return true;
				Thread.Sleep((int)(step * 1000));
				elapsed += step;
				sm = Save_MGR.instance;
			}
			// sm == null is not idle success (native UI path already learned this).
			return false;
		}

		static bool WaitForProjectLoadIdle_offMainThread(float timeoutSec) {
			var sm = Save_MGR.instance;
			float elapsed = 0f;
			const float step = 0.05f;
			while (sm != null && sm._isLoading && elapsed < timeoutSec) {
				Thread.Sleep((int)(step * 1000));
				elapsed += step;
				sm = Save_MGR.instance;
			}
			return sm != null && !sm._isLoading;
		}
		
		/// <summary>
		/// Executes a JSON-RPC command and returns the result (must be called from main thread)
		/// </summary>
		JObject ExecuteJsonRpc(string method, JObject @params) {
			// Reuse the existing JSON-RPC handler from Addon_SocketServer
			if (Addon_SocketServer.instance != null) {
				var request = new JObject {
					["method"] = method,
					["params"] = @params
				};
				var response = Addon_SocketServer.instance.ProcessRequestDirect(request);
				if (response == null) {
					return new JObject { ["success"] = false, ["error"] = "null JSON-RPC response" };
				}
				// ProcessRequestDirect returns full JSON-RPC envelopes; do not drop "error".
				if (response["error"] != null) {
					return new JObject {
						["success"] = false,
						["error"] = response["error"]
					};
				}
				return response["result"] as JObject ?? new JObject();
			}
			
			return new JObject { ["success"] = false, ["error"] = "JSON-RPC handler not available" };
		}
		
		/// <summary>
		/// Executes a JSON-RPC command on the main thread and waits for result
		/// </summary>
		JObject ExecuteJsonRpcSync(string method, JObject @params) {
			JObject result = null;
			bool completed = false;
			
			// Queue execution on main thread
			_mainThreadQueue.Enqueue(() => {
				if (Addon_SocketServer.DefersResponseUntilCryptomattePackIdle(method)
				    && Addon_SocketServer.instance != null) {
					Addon_SocketServer.instance.BeginCryptomattePackPublish(method, @params, r => {
						result = r;
						completed = true;
					});
					return;
				}
				result = ExecuteJsonRpc(method, @params);
				completed = true;
			});
			
			// Wait for completion (with timeout). Mesh/export RPCs need the long-op budget, not 1s.
			int timeout = 300000;
			int elapsed = 0;
			while (!completed && elapsed < timeout) {
				Thread.Sleep(10);
				elapsed += 10;
			}
			
			if (!completed) {
				return new JObject { ["error"] = "Command execution timeout" };
			}
			
			return result ?? new JObject { ["error"] = "No result" };
		}
		
		/// <summary>
		/// Converts JSON-RPC response to REST-friendly format
		/// </summary>
		JObject ConvertToRestResponse(JObject jsonRpcResult) {
			if (jsonRpcResult == null) return new JObject();
			
			// If it already has a "success" field, return as-is
			if (jsonRpcResult["success"] != null) {
				return jsonRpcResult;
			}
			
			// Otherwise, wrap in data field
			return new JObject { ["data"] = jsonRpcResult };
		}
		
		/// <summary>
		/// Adds CORS headers to response
		/// </summary>
		void AddCorsHeaders(HttpListenerResponse response) {
			if (_allowedOrigins == "*") {
				response.AddHeader("Access-Control-Allow-Origin", "*");
			}
			else {
				response.AddHeader("Access-Control-Allow-Origin", _allowedOrigins);
			}
			response.AddHeader("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS");
			response.AddHeader("Access-Control-Allow-Headers", "Content-Type, Authorization");
		}
		
		/// <summary>
		/// Handles CORS preflight requests
		/// </summary>
		void HandleCorsPreflight(HttpListenerResponse response) {
			AddCorsHeaders(response);
			response.StatusCode = 200;
		}
	}
}
