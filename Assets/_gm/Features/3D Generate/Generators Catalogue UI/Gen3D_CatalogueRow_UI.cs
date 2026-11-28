using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.IO;
using System.IO.Compression;
using UnityEngine.Networking;
using System;

namespace spz {

	//represents an entry inside the catalogue list.
	//Describes one of the 3d generators which can be downloaded by the user.
	//For example, Trellis, Dora, etc.
	public class Gen3D_CatalogueRow_UI : MonoBehaviour {
	    // Download attempts on one mirror before switching to the next (see download loop).
	    const int MirrorAttemptsBeforeFallback = 4;

	    [SerializeField] Button _download_button;
	    [SerializeField] Button _showInExplorer_button;
	    [SerializeField] Button _moreInfo_button;//visit the website to learn more.
	    [Space(10)]
	    [SerializeField] RawImage _rawImg;
	    [SerializeField] TextMeshProUGUI _headerText;
	    [SerializeField] TextMeshProUGUI _descriptionText;
	    [SerializeField] GameObject _nonCommercial_badge;//enabled to signal that this entry is for demo only.
	    [Space(10)]
	    [SerializeField] GameObject _progressBar;
	    [SerializeField] Transform _progressBar_stretchMe;
	    [SerializeField] TextMeshProUGUI _onReady_text;

	    Gen3D_Catalogue_UI _wholeCataloguePanel;

	    Coroutine _onDownloadRepo_crtn = null;
	    Coroutine _loadThumbnail_crtn;
	    /// <summary>Mirror URL currently handed to <see cref="Download_MGR"/> (for cancel on disable).</summary>
	    string _activeDownloadUrl;

	    DownloadInfo _download_info;
	    string _moreInfo_url;
	    string _title;
	    bool _isNonCommercial;


	    [Serializable]
	    public class DownloadInfo {
	        public string[] mirrors { get; set; } 
	        public string zip_name { get; set; }  
	        public string extract_path { get; set; }
	        public string description { get; set; } 
	        public int CurrentUrlIndex { get; set; } = 0;  
	        public int AttemptsForCurrentUrl { get; set; } = 0;  
	    }

	    public class CatalogueRow_initArg {
	        public List<string> imageUrls;
	        public string title;
	        public string description;
	        public DownloadInfo download_info;
	        public string info_url;
	        public bool isNonCommercial;
	        public string onReadyMessage = "Downloaded. Double-click its 'run-fp16.bat' file";
	    }


	    public void Init(Gen3D_Catalogue_UI wholeCataloguePanel, CatalogueRow_initArg arg) {
	        _wholeCataloguePanel = wholeCataloguePanel;

	        if(_headerText != null){ _headerText.text = arg.title; }
	        if(_descriptionText != null){ _descriptionText.text = arg.description; }
	        _download_info = arg.download_info;
	        _moreInfo_url = arg.info_url;
	        _title = arg.title;
	        _isNonCommercial = arg.isNonCommercial;
	        if(_nonCommercial_badge != null){ _nonCommercial_badge.SetActive(arg.isNonCommercial); }
	        if(_onReady_text != null){ _onReady_text.text = arg.onReadyMessage; }

	        // Start loading the thumbnail
	        if (_loadThumbnail_crtn != null) { StopCoroutine(_loadThumbnail_crtn); }
	        if(arg.imageUrls != null && arg.imageUrls.Count > 0){
	            _loadThumbnail_crtn = StartCoroutine(LoadThumbnail_crtn(arg.imageUrls.ToArray()));
	        }
	    }


	    void OnButton_Download(){
	        if (_onDownloadRepo_crtn != null) { StopCoroutine(_onDownloadRepo_crtn); }
	        _onDownloadRepo_crtn = StartCoroutine(OnDownload_crtn());
	    }

	    void OnButton_MoreInfo() {
	        if(string.IsNullOrEmpty(_moreInfo_url)){ return; }
	        Application.OpenURL(_moreInfo_url);
	    }


	    string ResolvedExtractDir(){
	        if(_download_info == null){ return null; }
	        return DownloadManager2Paths.AbsoluteExtractPath(
	            _download_info.extract_path, DownloadManager2.AppFolder());
	    }

	    bool warn_if_directoryExists(){
	        string dir = ResolvedExtractDir();
	        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) { return false; }

	        string[] topLevelItems = Directory.GetFileSystemEntries(dir);
	        if (topLevelItems.Length == 0) { return false; }
	        // Archive still sitting there (whole zip or split parts) is not an install — extract/retry may proceed.
	        string zipName = Path.GetFileName(_download_info.zip_name ?? "");
	        bool onlyArchive = (!string.IsNullOrEmpty(zipName) && topLevelItems.Length == 1
	                && string.Equals(Path.GetFileName(topLevelItems[0]), zipName, StringComparison.OrdinalIgnoreCase))
	            || DownloadManager2Paths.IsOnlySplitArchiveLanded(dir, _download_info.zip_name, topLevelItems);
	        if(onlyArchive){ return false; }

	        string msg = $"Destination folder not empty. First, please delete the folder:\n{dir}";
	        _wholeCataloguePanel?.statusText?.ShowStatusText(msg, 8);
	        return true;
	    }

	    bool create_dir() {
	        string dir = ResolvedExtractDir();
	        if(string.IsNullOrEmpty(dir)){
	            _wholeCataloguePanel?.statusText?.ShowStatusText("Failed to create directory: path outside app folder", 8);
	            _progressBar.SetActive(false);
	            return false;
	        }
	        try {
	            Directory.CreateDirectory(dir);
	            return true;
	        } catch (System.Exception e) {
	            _wholeCataloguePanel?.statusText?.ShowStatusText($"Failed to create directory: {e.Message}", 8);
	            _progressBar.SetActive(false);
	            return false;
	        }
	    }

	    IEnumerator OnDownload_crtn() {
	        if(_download_info == null){ 
	            _onDownloadRepo_crtn = null; yield break; }

	        _download_info.CurrentUrlIndex = 0;
	        _download_info.AttemptsForCurrentUrl = 0;
        
	        if(warn_if_directoryExists()){ 
	            _onDownloadRepo_crtn = null; yield break; }

	        if(!create_dir()){
	            _onDownloadRepo_crtn = null; yield break; }

	        _download_button.gameObject.SetActive(false);
	        _progressBar.SetActive(true);
	        _progressBar_stretchMe.localScale = new Vector3(0.0001f, 1, 1);

	        string zipName = Path.GetFileName(_download_info.zip_name ?? "");
	        if(string.IsNullOrEmpty(zipName) || string.IsNullOrEmpty(ResolvedExtractDir())){
	            _wholeCataloguePanel?.statusText?.ShowStatusText("Download path is invalid", 8);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = true;
	            _progressBar.SetActive(false);
	            _onDownloadRepo_crtn = null;
	            yield break;
	        }
	        string zipPath = Path.Combine(ResolvedExtractDir(), zipName);
	        // Download attempt
	        bool downloadSuccess = false;
	        if(_download_info.mirrors == null || _download_info.mirrors.Length == 0){
	            _wholeCataloguePanel?.statusText?.ShowStatusText("Download has no mirror URLs", 8);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = true;
	            _progressBar.SetActive(false);
	            _onDownloadRepo_crtn = null;
	            yield break;
	        }
	        while (!downloadSuccess && _download_info.CurrentUrlIndex < _download_info.mirrors.Length) {
	            string currentUrl = _download_info.mirrors[_download_info.CurrentUrlIndex];
	            _activeDownloadUrl = currentUrl;

	            if (Download_MGR.instance == null) {
	                _wholeCataloguePanel?.statusText?.ShowStatusText("Download manager unavailable", 5);
	                break;
	            }
	            var hub = DownloadManager2.EnsureExists();
	            if(hub.JobBlocksCatalogGet(_download_info.extract_path)){
	                _wholeCataloguePanel?.statusText?.ShowStatusText("Uninstall is still running for this generator", 8);
	                _download_button.gameObject.SetActive(true);
	                _download_button.interactable = true;
	                _progressBar.SetActive(false);
	                _onDownloadRepo_crtn = null;
	                yield break;
	            }
	            if(hub.ObserveOrAttach(
	                _download_info.extract_path,
	                _download_info.zip_name,
	                _title,
	                _moreInfo_url,
	                _isNonCommercial,
	                _download_info.mirrors)){
	                hub.SetActiveMirror(_download_info.extract_path, currentUrl);
	                hub.OpenDock();
	            }
	            Download_MGR.instance.DownloadFile(
	                currentUrl,
	                zipPath,
	                (progress) => {
	                    DownloadManager2.instance?.ReportDownloadProgress(_download_info.extract_path, progress);
	                    float p = progress < 0f ? 0f : progress;
	                    if(_progressBar_stretchMe != null){
	                        _progressBar_stretchMe.localScale = new Vector3(p * 0.8f, 1, 1);
	                    }
	                },
	                false
	            );
	            while (Download_MGR.instance != null && Download_MGR.instance.IsDownloading(currentUrl)) {
	                yield return null;
	            }
	            _activeDownloadUrl = null;
	            if(DownloadManager2.instance != null
	               && DownloadManager2.instance.TryGetJob(_download_info.extract_path, out var cancelledJob)
	               && cancelledJob.phase == DownloadManager2InstallSignals.PhaseCancelled){
	                downloadSuccess = false;
	                break;
	            }
	            if (File.Exists(zipPath)) {
	                downloadSuccess = true;
	                break;
	            }
	            // Retry the primary (fast) mirror several times with backoff before falling back.
	            // The secondary mirror can be ~1000x slower, so one transient failure must not switch to it.
	            _download_info.AttemptsForCurrentUrl++;
	            float retryDelay;
	            if (_download_info.AttemptsForCurrentUrl >= MirrorAttemptsBeforeFallback) {
	                _download_info.CurrentUrlIndex++;
	                _download_info.AttemptsForCurrentUrl = 0;
	                retryDelay = 1f;
	            } else {
	                retryDelay = 5f * _download_info.AttemptsForCurrentUrl;
	            }
	            yield return new WaitForSeconds(retryDelay);
	        }//end while

	        if (!downloadSuccess) {
	            _wholeCataloguePanel?.statusText?.ShowStatusText($"Failed to download {_download_info.description} - Check Connection / VPN", 8);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = true;//allow to re-press it.
	            _progressBar.SetActive(false);
	            _onDownloadRepo_crtn = null;
	            yield break;
	        }
	        ExtractZip(zipPath);
	        _onDownloadRepo_crtn = null;
	    }


	    void ExtractZip(string zipPath){
	        if(_download_info != null
	           && DownloadManager2.instance != null
	           && DownloadManager2.instance.IsHubAttached(_download_info.extract_path)){
	            _progressBar.SetActive(false);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = false;
	            return;
	        }
	        string joinedTemp = null;
	        string[] splitParts = null;
	        try {
	            string dest = ResolvedExtractDir();
	            if(string.IsNullOrEmpty(dest)){
	                throw new System.IO.IOException("extract path is invalid");
	            }
	            // Multi-file packages (x.zip.001… or x.z01… + x.zip): join into one archive first.
	            string packDir = Path.GetDirectoryName(zipPath);
	            splitParts = DownloadManager2Paths.FindSplitZipParts(packDir, Path.GetFileName(zipPath));
	            string sourceZip = zipPath;
	            if(splitParts != null){
	                joinedTemp = Path.Combine(Path.GetTempPath(), "spz-joined-" + System.Guid.NewGuid().ToString("N") + ".zip");
	                if(!DownloadManager2Paths.JoinSplitZipParts(splitParts, joinedTemp)){
	                    throw new System.IO.IOException("could not join split archive parts");
	                }
	                sourceZip = joinedTemp;
	            }
	            if(!DownloadManager2Paths.ZipEntriesStayUnder(sourceZip, dest)){
	                _wholeCataloguePanel?.statusText?.ShowStatusText("Failed to extract: zip path escape", 8);
	                _progressBar.SetActive(false);
	                _download_button.gameObject.SetActive(true);
	                _download_button.interactable = true;
	                return;
	            }
	            ZipFile.ExtractToDirectory(sourceZip, dest, true);
	            if(splitParts != null){
	                foreach(var part in splitParts){ if(File.Exists(part)) File.Delete(part); }
	            } else if (File.Exists(zipPath)) File.Delete(zipPath);
	            _progressBar_stretchMe.localScale = new Vector3(1, 1, 1);
	            _progressBar.SetActive(false);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = false;//all is good, downloaded. Keep non-interactible
	        }
	        catch (System.Exception e) {
	            string msg = $"Failed to extract {_download_info.description}:\n{e.Message}";
	            _wholeCataloguePanel?.statusText?.ShowStatusText(msg, 8);
	            _progressBar.SetActive(false);
	            _download_button.gameObject.SetActive(true);
	            _download_button.interactable = true;//true, allow to re-press it.
	        }
	        finally {
	            if(joinedTemp != null){ try { if(File.Exists(joinedTemp)) File.Delete(joinedTemp); } catch { } }
	        }
	    }


	    IEnumerator LoadThumbnail_crtn(string[] imageUrls) {
	        for (int i=0; i < imageUrls.Length; i++) {
	            using (UnityWebRequest www = UnityWebRequestTexture.GetTexture(imageUrls[i])) {
	                yield return www.SendWebRequest();

	                if (www.result == UnityWebRequest.Result.Success) {
	                    var texture = DownloadHandlerTexture.GetContent(www);
	                    _rawImg.texture = texture;
	                    _loadThumbnail_crtn = null;
	                    yield break;  // Successfully loaded an image, stop trying
	                }
	                //Continue to next URL if this one fails
	            }
	        }
	        _loadThumbnail_crtn = null;
	        Debug.LogError("Failed to load image from all provided URLs");
	    }


	    void UpdateButtonStates(){
	        if (_download_info == null) { return; }

	        bool isDownloading = _onDownloadRepo_crtn != null;
	        bool hasExistingFiles = false;

	        string extractDir = ResolvedExtractDir();
	        bool archiveOnly = false;
	        if (!string.IsNullOrEmpty(extractDir) && Directory.Exists(extractDir)) {
	            string[] topLevelItems = Directory.GetFileSystemEntries(extractDir);
	            hasExistingFiles = topLevelItems.Length > 0;
	            string zipName = Path.GetFileName(_download_info.zip_name ?? "");
	            archiveOnly = hasExistingFiles && (
	                (!string.IsNullOrEmpty(zipName) && topLevelItems.Length == 1
	                 && string.Equals(Path.GetFileName(topLevelItems[0]), zipName, StringComparison.OrdinalIgnoreCase))
	                || DownloadManager2Paths.IsOnlySplitArchiveLanded(extractDir, _download_info.zip_name, topLevelItems));
	        }

	        // Update download button. A leftover zip / split set is not an install — keep Download.
	        bool shouldShowDownloadButton = !isDownloading && (!hasExistingFiles || archiveOnly);
	        if (_download_button.gameObject.activeSelf != shouldShowDownloadButton) {
	            _download_button.gameObject.SetActive(shouldShowDownloadButton);
	            _download_button.interactable = shouldShowDownloadButton;
	        }

	        // Update explorer button
	        bool shouldShowExplorerButton = hasExistingFiles && !isDownloading;
	        if (_showInExplorer_button.gameObject.activeSelf != shouldShowExplorerButton){
	            _showInExplorer_button.gameObject.SetActive(shouldShowExplorerButton);
	            _showInExplorer_button.interactable = shouldShowExplorerButton;
	            _onReady_text.gameObject.SetActive(shouldShowExplorerButton);
	        }
	    }


	    void OnButton_ShowInExplorer(){
	        if(_download_info == null){ return; }
	        // Using the provided OpenSubdir_and_theURL functionality
	        // We pass the extract path as the absolute file path and empty string as URL
	        string path = Path.Combine( Directory.GetParent(Application.dataPath).FullName, 
	                                    _download_info.extract_path );
	         // Open the folder on user's computer.
	        path = path.Replace('\\', '/'); // Normalize the path
			if (!string.IsNullOrEmpty(path)){
	            Application.OpenURL(path);
	        }
	    }


	    int _numUpdatesSinceAwake = 0;
	    void Update(){
	        _numUpdatesSinceAwake++;
	        if(_numUpdatesSinceAwake < 3){ 
	             // Force both rect transform and canvas updates, to ensure thumb's aspect ratio fitter resizes.
	            LayoutRebuilder.ForceRebuildLayoutImmediate(transform as RectTransform);
	        }
	        UpdateButtonStates();
	    }

	    void Awake() {
	        if (_download_button != null) _download_button.onClick.AddListener(OnButton_Download);
	        if (_moreInfo_button != null) _moreInfo_button.onClick.AddListener(OnButton_MoreInfo);
	        if (_showInExplorer_button != null) _showInExplorer_button.onClick.AddListener(OnButton_ShowInExplorer);
	        _progressBar.SetActive(false);
	    }

	    public void TryAttachLandedFolderToHub(){
	        if(_download_info == null){ return; }
	        if(string.IsNullOrEmpty(_download_info.extract_path) || string.IsNullOrEmpty(_download_info.zip_name)){
	            return;
	        }
	        string landed = DownloadManager2Paths.AbsoluteExtractPath(
	            _download_info.extract_path, DownloadManager2.AppFolder());
	        if(string.IsNullOrEmpty(landed) || !Directory.Exists(landed)){
	            if(!Directory.Exists(_download_info.extract_path)){ return; }
	            landed = _download_info.extract_path;
	        }
	        string[] items = Directory.GetFileSystemEntries(landed);
	        if(items == null || items.Length == 0){ return; }
	        bool onlyZip = (items.Length == 1
	            && string.Equals(Path.GetFileName(items[0]), _download_info.zip_name, System.StringComparison.OrdinalIgnoreCase))
	            || DownloadManager2Paths.IsOnlySplitArchiveLanded(landed, _download_info.zip_name, items);
	        var hub = DownloadManager2.EnsureExists();
	        if(hub.ObserveOrAttach(
	            _download_info.extract_path,
	            _download_info.zip_name,
	            _title,
	            _moreInfo_url,
	            _isNonCommercial,
	            _download_info.mirrors)){
	            var job = hub.TryGetJob(_download_info.extract_path, out var j) ? j : null;
	            if(job != null && !onlyZip
	               && !DownloadManager2.JobBlocksCatalogGet(job)
	               && job.phase != DownloadManager2InstallSignals.PhaseUninstalled
	               && job.phase != DownloadManager2InstallSignals.PhaseUninstalling
	               && job.phase != DownloadManager2InstallSignals.PhaseCancelled){
	                job.extracted = true;
	                if(!DownloadManager2.JobLaunchOwnsPhase(job)){
	                    job.phase = "idle";
	                }
	                string abs = hub.AbsoluteExtractForJob(job);
	                job.family = DownloadManager2Pack.DetectFamily(DownloadManager2Paths.ResolvePackRoot(abs));
	            }
	        }
	    }

	    void OnDisable() {
	        if (_onDownloadRepo_crtn != null){
	            bool hubAttached = _download_info != null
	                && DownloadManager2.instance != null
	                && DownloadManager2.instance.IsHubAttached(_download_info.extract_path);
	            if(hubAttached){
	                // Unity stops this GO's coroutines on disable; clear the flag so
	                // UpdateButtonStates does not keep treating the row as in-flight.
	                _onDownloadRepo_crtn = null;
	                if (_loadThumbnail_crtn != null) {
	                    StopCoroutine(_loadThumbnail_crtn);
	                    _loadThumbnail_crtn = null;
	                }
	                return;
	            }
	            //show in both, in case if the panel is closed:
	            _wholeCataloguePanel?.statusText?.ShowStatusText($"Download Cancelled", 8);
	            Viewport_StatusText.instance?.ShowStatusText($"Download Cancelled", false, 8, false);

	            CancelActiveCatalogueDownload();
	            StopCoroutine(_onDownloadRepo_crtn);
	            _onDownloadRepo_crtn = null;
	            _progressBar.SetActive(false);
	            if (_download_button != null) {
	                _download_button.gameObject.SetActive(true);
	                _download_button.interactable = true;
	            }
	        }
	        if (_loadThumbnail_crtn != null) {
	            StopCoroutine(_loadThumbnail_crtn);
	            _loadThumbnail_crtn = null;
	        }
	    }

	    /// <summary>
	    /// Stopping the row coroutine alone left Download_MGR writing the zip; UpdateButtonStates then
	    /// treated the partial file as a successful install (false Ready / Explorer).
	    /// </summary>
	    void CancelActiveCatalogueDownload() {
	        string url = _activeDownloadUrl;
	        _activeDownloadUrl = null;
	        if (!string.IsNullOrEmpty(url) && Download_MGR.instance != null)
	            Download_MGR.instance?.CancelDownload(url);
	        if (_download_info == null || string.IsNullOrEmpty(_download_info.extract_path))
	            return;
	        string zipPath = DownloadManager2Paths.ResolveExistingZip(
	            _download_info.extract_path, _download_info.zip_name, DownloadManager2.AppFolder());
	        try {
	            if (!string.IsNullOrEmpty(zipPath) && File.Exists(zipPath))
	                File.Delete(zipPath);
	        } catch { /* best-effort partial cleanup */ }
	    }
	}
}//end namespace
