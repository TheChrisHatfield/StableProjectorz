using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace spz {

	//never gets switched of (unlike the UI panels that request these downloads).
	public class Download_MGR : MonoBehaviour{
	    public static Download_MGR instance { get; private set; } = null;

	    /// <summary>Abort a GET that receives no new bytes for this long (real-time seconds).</summary>
	    public const float StallTimeoutSeconds = 120f;

	    // has all current downloads:
	    Dictionary<string, UnityWebRequest> _url_to_Request = new Dictionary<string, UnityWebRequest>();
	    Dictionary<string,Coroutine> _url_to_Download_crtn  = new Dictionary<string, Coroutine>();

	    public bool IsDownloading(string fileUrl) =>  _url_to_Download_crtn.ContainsKey(fileUrl);


	    public void CancelDownload(string fileUrl){
	        if (_url_to_Request.TryGetValue(fileUrl, out UnityWebRequest request))
	        {
	            request.Abort();
	            request.Dispose();
	            _url_to_Request.Remove(fileUrl);
	        }

	        if (_url_to_Download_crtn.TryGetValue(fileUrl, out Coroutine crtn))
	        {
	            if (crtn != null) { StopCoroutine(crtn); }
	            _url_to_Download_crtn.Remove(fileUrl);
	        }
	    }


	    public void DownloadFile( string fileUrl="",  string absFilepath_withExten = "", 
	                              System.Action<float>onProgress = null,  bool printStatusMsg=true){
	        // ContainsKey, not a null-check on the handle: a placeholder null is stored below while the coroutine starts.
	        if(_url_to_Download_crtn.ContainsKey(fileUrl)){ return; }//already downloading

	        // Unity runs the coroutine synchronously up to its first yield. If setup fails there, the coroutine
	        // has already removed its own entries and finished. Only record the handle while it is still live;
	        // re-adding a finished handle made IsDownloading() true forever and blocked every retry of this URL.
	        _url_to_Download_crtn[fileUrl] = null;
	        Coroutine crtn = StartCoroutine(DownloadFile_crtn(fileUrl, absFilepath_withExten, onProgress, printStatusMsg) );
	        if(_url_to_Download_crtn.ContainsKey(fileUrl)){
	            _url_to_Download_crtn[fileUrl] = crtn;
	        }
	    }


	    IEnumerator DownloadFile_crtn( string fileUrl,  string absFilepath_withExten,  
	                                   System.Action<float> onProgress, bool printStatusMsg ){

	        UnityWebRequest request = new UnityWebRequest(fileUrl, UnityWebRequest.kHttpVerbGET);
	        _url_to_Request[fileUrl] = request;
	        bool keepFile = false;
	        bool setupOk = false;
	        try {
	            string dir = Path.GetDirectoryName(absFilepath_withExten);
	            if (!string.IsNullOrEmpty(dir))
	                Directory.CreateDirectory(dir);
	            var fileHandler = new DownloadHandlerFile(absFilepath_withExten);
	            fileHandler.removeFileOnAbort = true;
	            request.downloadHandler = fileHandler;
	            request.SendWebRequest();
	            setupOk = true;
	        } catch (System.Exception e) {
	            Debug.LogWarning("Downloading failed: " + e.Message);
	            onProgress?.Invoke(-1f);
	        }
	        if(!setupOk){
	            _url_to_Download_crtn.Remove(fileUrl);
	            _url_to_Request.Remove(fileUrl);
	            try { request.Dispose(); } catch { /* already disposed */ }
	            TryDeleteDownloadFile(absFilepath_withExten);
	            yield break;
	        }

	        try {
	            // Stall watchdog: a connection that stops delivering bytes (progress frozen at some %) never
	            // reaches isDone on its own. Abort after StallTimeoutSeconds with no new bytes.
	            ulong lastBytes = 0;
	            float lastByteChange = Time.realtimeSinceStartup;
	            while (!request.isDone){
	                string msg = $"<b>Downloading</b>  {fileUrl}  <b>and storing it into</b>  {absFilepath_withExten}";
	                float p01 = ResolveProgress01(request.downloadProgress, request.downloadedBytes, request.GetResponseHeader("Content-Length"));
	                prnt(printStatusMsg, msg, p01, showProgress:true);
	                onProgress?.Invoke(p01);
	                ulong now = request.downloadedBytes;
	                if (now != lastBytes){
	                    lastBytes = now;
	                    lastByteChange = Time.realtimeSinceStartup;
	                } else if (Time.realtimeSinceStartup - lastByteChange > StallTimeoutSeconds){
	                    Debug.LogWarning($"Download stalled (no bytes for {StallTimeoutSeconds:0}s): {fileUrl}");
	                    request.Abort();
	                    break;
	                }
	                yield return null;
	            }

	            if (request.result != UnityWebRequest.Result.Success){
	                if (printStatusMsg){
	                    string msg = "Downloading failed: " + request.error;
	                    prnt(printStatusMsg, msg, request.downloadProgress, showProgress:false);
	                }
	                // Terminal failure: never report 1.0 — callers (ControlNet gate) treat 1.0 as "file landed".
	                // Negative progress is the failure sentinel; Gen3D/ShadowR still use File.Exists + IsDownloading.
	                onProgress?.Invoke(-1f);
	            }else{
	                long len = 0;
	                try {
	                    if(File.Exists(absFilepath_withExten)){
	                        len = new FileInfo(absFilepath_withExten).Length;
	                    }
	                } catch { len = 0; }
	                if(len <= 0){
	                    Debug.LogWarning("Downloading failed to save: download body was empty");
	                    onProgress?.Invoke(-1f);
	                } else {
	                    if (printStatusMsg){
	                        string msg = "<b>File downloaded and saved to</b> " + absFilepath_withExten;
	                        prnt(printStatusMsg, msg, 1f, showProgress:false);
	                    }
	                    keepFile = true;
	                    onProgress?.Invoke(1.0f);//ensure 100% only after bytes are on disk
	                }
	            }
	        } finally {
	            _url_to_Download_crtn.Remove(fileUrl);
	            _url_to_Request.Remove(fileUrl);
	            try { request.Dispose(); } catch { /* already disposed by CancelDownload */ }
	            if(!keepFile){ TryDeleteDownloadFile(absFilepath_withExten); }
	        }
	    }


		    /// <summary>
	    /// Unity's downloadProgress stays 0 until it knows the total size. When it reports 0 but the response
	    /// carried a Content-Length, derive the fraction from bytes received so the bar moves during the transfer.
	    /// Returns 0 when the size is unknown (callers keep the bar at 0 until the file lands).
	    /// </summary>
	    public static float ResolveProgress01(float unityProgress, ulong downloadedBytes, string contentLengthHeader){
	        if(unityProgress > 0f){ return Mathf.Clamp01(unityProgress); }
	        if(long.TryParse(contentLengthHeader, out long total) && total > 0){
	            // Never reach 1.0 from bytes alone: 1.0 means "file landed" (ControlNet gate), and the
	            // request may still be finishing after the last byte arrives.
	            return Mathf.Min(0.999f, Mathf.Clamp01((float)((double)downloadedBytes / total)));
	        }
	        return 0f;
	    }

    static void TryDeleteDownloadFile(string path){
	        if(string.IsNullOrEmpty(path)){ return; }
	        try {
	            if(File.Exists(path)){ File.Delete(path); }
	        } catch { /* dest may still be locked by the handler until Dispose in finally */ }
	    }


	    void prnt(bool print, string msg, float progress01, bool showProgress){
	        if(!print){ return; }
	        Viewport_StatusText.instance?.ShowStatusText(msg, false,  showProgress?12:10,  showProgress?false:true);
	        Viewport_StatusText.instance?.ReportProgress(progress01);
	    }
    

	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;
	    }

	    void OnDestroy(){
	        // Clean up any ongoing requests
	        foreach (var request in _url_to_Request.Values){
	            if (request != null){
	                request.Abort();
	                request.Dispose();
	            }
	        }
	    }
	}
}//end namespace
