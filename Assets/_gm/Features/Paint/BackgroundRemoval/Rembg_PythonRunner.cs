using Lavender.Systems;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;


namespace spz {

	// Similar to ShadowR_PythonRunner, but for "rembg-stable-projectorz" repository.
	// It can remove backgrounds from images, reading them from code/input, saving output to code/output.
	public class Rembg_PythonRunner : MonoBehaviour{
	    public static Rembg_PythonRunner instance { get; private set; } = null;


	    [SerializeField] Rembg_RepoInit _repoInit; // Can download the "inspyrenet-stable-projectorz" repo

	    /// <summary>Active rembg CMD process — killed on cancel so VRAM/IO is not left racing the next run.</summary>
	    uint _activeProcessId;


	    public class Rembg_arg{
	        public int backgroundThresh_0_255 = 20;
	        public int foregroundThresh_0_255 = 210;
	        public List<Texture2D> input;
	        public bool destroyInputTextures_whenDone;
	        public Action<List<Texture2D>> onReady;
	    }

	    // Public entry method to remove backgrounds from a GenData2D object.
	    // deleteInputTextures_whenDone: do you want us to dispose of these input textures.
	    // Useful when they don't belong to anyone.
	    //
	    // NOTICE: remember to destroy the Texture2D returned via onReady, when you no longer need them.
	    public void RemoveBackground_Rembg( Rembg_arg arg ){
	        if (arg == null || arg.input == null || arg.input.Count == 0) {
	            Viewport_StatusText.instance?.ShowStatusText("Background Removal needs an image.", false, 4, true);
	            return;
	        }
	        if (_repoInit == null) {
	            Viewport_StatusText.instance?.ShowStatusText("Background Removal is not set up.", false, 4, true);
	            return;
	        }
	        if (_repoInit.ShouldDownload()){
	            _repoInit.ShowPanel();
	            return;
	        }
	        if (SD_Neural_Models.instance != null)
	            SD_Neural_Models.instance?.UnloadModelCheckpoint();
	        StartCoroutine( Rembg_crtn(arg) );
	    }

    
	    // runs the background removal workflow.
	    IEnumerator Rembg_crtn( Rembg_arg arg ){
	        var hub = StableDiffusion_Hub.instance;
	        if (hub == null) {
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Cannot remove backgrounds until Stable Diffusion is connected.", false, 4, true);
	            yield break;
	        }
	        // Ensure nothing else is generating:
	        if (hub._isGeneratingWhat != Generate_RequestingWhat.nothing){
	            string msg = "Cannot remove backgrounds while another generation is already in progress.";
	            Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, true);
	            yield break;
	        }
	        bool isSuccess = hub.SubmitCustomWorkflow( Generate_RequestingWhat.rembg_backgroundRemoval, 
	                                                                            sendPayload: false);
	        if (!isSuccess){ yield break; }

	        GenerateButtons_UI.OnConfirmed_StartedGenerate();

	        bool finishedUi = false;
	        void FinishRembgUi(bool canceled) {
	            if (finishedUi) return;
	            finishedUi = true;
	            GenerateButtons_UI.OnConfirmed_FinishedGenerate(canceled: canceled);
	            StableDiffusion_Hub.instance?.MarkCustomWorkflow_Done();
	        }

	        // C# forbids yield inside try/catch/finally. Keep setup in try/catch; yield lives outside.
	        string rembgPath;
	        string fullCommand;
	        string outputDir;
	        int numFilesNeeded;
	        try {
	            string exeDirectory = Directory.GetParent(Application.dataPath).FullName;
	            rembgPath = Path.Combine(exeDirectory, "rembg-stable-projectorz");

	            string runPath   = Path.Combine(rembgPath, "run.bat");
	            string inputDir  = Path.Combine(rembgPath, "code", "input");
	            outputDir = Path.Combine(rembgPath, "code", "output");

	            string extraArgs = $"--alpha_matting --foreground_thresh {arg.foregroundThresh_0_255} --background_thresh {arg.backgroundThresh_0_255}";
	            string runCommand = $"\"{runPath}\" {extraArgs}";

	            fullCommand =
	                  "echo Launching Rembg process... "
	                + "&& echo. && echo If stuck, close other windows."
	                + $"&& call {runCommand}";

	            SD_FileUtils.CleanDirectory(inputDir);
	            SD_FileUtils.CleanDirectory(outputDir);
	            numFilesNeeded = Prepare_InputTextures_into_Dir(arg.input, inputDir);

	            if (arg.destroyInputTextures_whenDone){
	                arg.input.ForEach( t=>DestroyImmediate(t) );
	                arg.input.Clear();
	            }
	        } catch (System.Exception e) {
	            Debug.LogException(e);
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Background Removal failed to start (see log).", false, 6, true);
	            FinishRembgUi(canceled: true);
	            yield break;
	        }

	        string message = "Background Removal started. A black window may appear for background removal.";
	        Viewport_StatusText.instance?.ShowStatusText(message, false, 10, false);

	        bool ranOk = false;
	        yield return StartCoroutine(RunCommand_crtn(rembgPath, fullCommand, isCanFinish, ok => ranOk = ok));

	        bool isCanFinish(){
	            int fileCount = SD_FileUtils.CountFiles_withExtensions(outputDir, ".png", ".jpg", ".tga");
	            if (fileCount != numFilesNeeded){ return false; }
	            return SD_FileUtils.IsAllFilesReady(outputDir, ".png", ".jpg", ".tga");
	        }
	        if (!ranOk){
	            Viewport_StatusText.instance?.ShowStatusText(
	                "Background Removal failed to start (see log).", false, 6, true);
	            FinishRembgUi(canceled: true);
	            yield break;
	        }
	        FinishRembgUi(canceled: false);

	        List<Texture2D> generatedTextures = TextureTools_SPZ.LoadTextures_FromDir(outputDir).ToList();
	        arg.onReady?.Invoke( generatedTextures );
	    }


	    void OnCancelRembg_Button(){
	        var hub = StableDiffusion_Hub.instance;
	        if (hub == null || hub._isGeneratingWhat != Generate_RequestingWhat.rembg_backgroundRemoval){
	            return;
	        }
	        KillActiveRembgProcess();
	        StopAllCoroutines();
	        GenerateButtons_UI.OnConfirmed_FinishedGenerate(canceled: true);
	        hub.MarkCustomWorkflow_Done();
	    }

	    void KillActiveRembgProcess(){
	        if (_activeProcessId == 0) return;
	        uint pid = _activeProcessId;
	        _activeProcessId = 0;
	        try {
	            StartExternalProcess.KillProcessTree(pid);
	            Debug.Log($"[Rembg_PythonRunner] Killed process tree {pid} on cancel.");
	        } catch (Exception ex) {
	            Debug.LogWarning($"[Rembg_PythonRunner] KillProcessTree({pid}) failed: {ex.Message}");
	        }
	    }


	    // Copies the textures from a GenData2D into the input folder so Rembg can process them.
	    // "inputDir" Path to the 'code/input/' folder in the rembg.
	    int Prepare_InputTextures_into_Dir( List<Texture2D> inputTextures,  string inputDir){

	        if (inputTextures == null) return 0;
	        for (int i=0; i<inputTextures.Count; i++){
	            Texture2D tex  = inputTextures[i];
	            if (tex == null) continue;
	            string texPath = Path.Combine(inputDir, i.ToString());
	            TextureTools_SPZ.EncodeAndSaveTexture(tex, texPath);
	        }
	        int numFiles_inDir = SD_FileUtils.CountFiles_withExtensions(inputDir, ".png", ".jpg", ".tga");
	        return numFiles_inDir;
	    }


	    // Launches a CMD that calls our run.bat script, then yields until `func_isCanFinish` is true.
	    // Invokes <paramref name="reportOk"/> with false if spawn fails (caller must not treat as success).
	    IEnumerator RunCommand_crtn(string workingDirectory, string fullCommand, Func<bool> func_isCanFinish, Action<bool> reportOk){
	        Debug.Log($"Attempting to run command in directory: {workingDirectory}");
	        Debug.Log($"Full command: {fullCommand}");

	        uint processId = StartExternalProcess.Run_Bat_or_Shortcut_or_Command(fullCommand, isJustFile: false, workingDirectory, keepWindow:true, hidden:false);

	        if (processId == 0){
	            Debug.LogError("Failed to start process. Process ID is 0.");
	            reportOk?.Invoke(false);
	            yield break;
	        }
	        _activeProcessId = processId;
	        Debug.Log($"Process started with ID: {processId}");

	        try {
	            const float maxWaitSec = 600f; // 10 min — hung rembg must not block SD forever
	            float waited = 0f;
	            while (!func_isCanFinish()){
	                if (!StartExternalProcess.IsProcessRunning(processId)){
	                    Debug.LogWarning($"[Rembg_PythonRunner] Process {processId} exited before outputs were ready.");
	                    reportOk?.Invoke(false);
	                    yield break;
	                }
	                if (waited >= maxWaitSec){
	                    Debug.LogError($"[Rembg_PythonRunner] Timed out after {maxWaitSec}s waiting for outputs.");
	                    reportOk?.Invoke(false);
	                    yield break;
	                }
	                yield return new WaitForSeconds(0.2f);
	                waited += 0.2f;
	            }
	            reportOk?.Invoke(true);
	        } finally {
	            if (_activeProcessId == processId)
	                _activeProcessId = 0;
	        }
	    }

	    void Awake(){
	        if(instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	    }

	    void Start(){
	        GenerateButtons_UI.OnCancelGenerationButton += OnCancelRembg_Button;
	    }

	    void OnDestroy(){
	        GenerateButtons_UI.OnCancelGenerationButton -= OnCancelRembg_Button;
	        ReleaseGenerationGate_ifMine();
	        KillActiveRembgProcess();
	        if (instance == this) instance = null;
	    }

	    // Rembg_crtn dies with this component, so its MarkCustomWorkflow_Done can never run. Leaving the
	    // hub in rembg_backgroundRemoval keeps Generate stuck in Cancel and refuses every later request.
	    void ReleaseGenerationGate_ifMine(){
	        var hub = StableDiffusion_Hub.instance;
	        if (hub == null){ return; }
	        if (hub._isGeneratingWhat != Generate_RequestingWhat.rembg_backgroundRemoval){ return; }
	        GenerateButtons_UI.OnConfirmed_FinishedGenerate(canceled: true);
	        hub.MarkCustomWorkflow_Done();
	    }
	}
}//end namespace
