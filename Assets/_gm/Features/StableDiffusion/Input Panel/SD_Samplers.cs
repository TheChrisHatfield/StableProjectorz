using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;
using Newtonsoft.Json;
using System;
using System.Linq;

namespace spz {

	[Serializable]
	public class SamplerOptions{
	    public string scheduler;
	    public string second_order;
	    public string brownian_noise;
	    public string uses_ensd;
	    public string discard_next_to_last_sigma;
	    public string solver_type;
	    // Add more options fields as needed, matching the keys in the JSON response.
	}


	[Serializable]
	public class Sampler{
	    public string name;
	    public string[] aliases;
	    public SamplerOptions options;
	}


	[Serializable]
	public class SamplersList{
	    public Sampler[] samplers;
	    public static SamplersList CreateFromJSON(string jsonString){
	        if (string.IsNullOrWhiteSpace(jsonString)) return null;
	        try {
	            var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	            return JsonConvert.DeserializeObject<SamplersList>("{\"samplers\":" + jsonString + "}", settings);
	        } catch {
	            return null;
	        }
	    }
	}


	// Sends a GET request to the IP with the Stable diffusion server.
	// Obtains a respons wiht a collection of available samplers (Euler a, SD++ Karras, and so on)
	// Populates its ui dropdown once ready.
	public class SD_Samplers : MonoBehaviour{
	    public static SD_Samplers instance { get; private set; } = null;


	    [SerializeField] TMP_Dropdown _samplers_dropdown;

	    public void ShowNotYetConnected() {
	        SdDisconnectPlaceholder.ApplyTo(_samplers_dropdown);
	    }

	    private SamplersList _listOfSamplers;
	    public SamplersList listOfSamplers => _listOfSamplers;
	    public Sampler value=> GetSelectedSampler(); //currently chosen in dropdown
    
	    // if we loaded from a save-file, we migth want to select a sampler.
	    // If we are not connected, this sampler won't be in the dropdown.
	    // But we can try to find it as soon a we connect next time;
	    string _prefferedSampler_viaLoad = "";


	    public Sampler GetSelectedSampler(){
	        if (_samplers_dropdown == null || _samplers_dropdown.options.Count == 0){ return null; }// No options in dropdown
	        if (_listOfSamplers == null || _listOfSamplers.samplers == null || _listOfSamplers.samplers.Length == 0){ return null; }// No samplers loaded

	        int selectedIndex = _samplers_dropdown.value;
	        if (selectedIndex < 0 || selectedIndex >= _samplers_dropdown.options.Count){ return null; }
	        if (selectedIndex >= _listOfSamplers.samplers.Length){ return null; }// Out of range protection

	        return _listOfSamplers.samplers[selectedIndex];
	    }

	    public string selectedSampler_name => value?.name ?? "";
	    public bool HasSamplerCatalog => _samplers_dropdown != null && _samplers_dropdown.options.Count > 0;
	    public bool HasLiveSamplerCatalog => SdAdaptiveModelStack.CatalogLooksLive(
	        _samplers_dropdown != null ? _samplers_dropdown.options.Count : 0,
	        _samplers_dropdown != null && _samplers_dropdown.options.Count > 0
	            ? _samplers_dropdown.options[0].text : null);

	    public void ClearPreferredFromLoad(){ _prefferedSampler_viaLoad = ""; }

	    public List<string> ListSamplerNames(){
	        var list = new List<string>();
	        if (_samplers_dropdown == null) return list;
	        for (int i = 0; i < _samplers_dropdown.options.Count; i++) {
	            var opt = _samplers_dropdown.options[i];
	            if (opt == null || string.IsNullOrEmpty(opt.text)) continue;
	            list.Add(opt.text);
	        }
	        return list;
	    }

	    /// <summary>Agent / MCP: select sampler by name (e.g. Euler). Partial match allowed.</summary>
	    public bool TrySelectSamplerByName(string name, out string resolvedName, out string error){
	        return TrySelectSamplerByName(name, out resolvedName, out error, exactOnly: false);
	    }

	    public bool TrySelectSamplerByName(string name, out string resolvedName, out string error, bool exactOnly){
	        resolvedName = "";
	        error = null;
	        if (string.IsNullOrEmpty(name)){ error = "sampler name is empty"; return false; }
	        if (_samplers_dropdown == null || _samplers_dropdown.options.Count == 0){
	            error = "sampler dropdown is empty (not connected?)";
	            return false;
	        }
	        string want = name.Trim();
	        var labels = new List<string>(_samplers_dropdown.options.Count);
	        for (int i = 0; i < _samplers_dropdown.options.Count; i++) {
	            var opt = _samplers_dropdown.options[i];
	            labels.Add(opt != null ? opt.text : null);
	        }
	        int ix = SdAdaptiveModelStack.FindExactCatalogName(labels, want);
	        if (ix < 0 && !exactOnly){
	            ix = labels.FindIndex(opt =>
	                opt != null && opt.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0);
	        }
	        if (ix < 0){
	            error = "sampler not in dropdown: " + want;
	            return false;
	        }
	        _samplers_dropdown.value = ix;
	        _samplers_dropdown.RefreshShownValue();
	        resolvedName = _samplers_dropdown.options[ix].text;
	        return true;
	    }


	    public void Save(SD_GenSettingsInput_UI fill_this){
	        fill_this.samplers = new SD_InputSamplers_SL();
	        fill_this.samplers.selectedSampler_name =  value?.name?? "";
	    }

	    public void Load(SD_GenSettingsInput_UI from_this){
	        if (from_this == null || from_this.samplers == null || _samplers_dropdown == null) return;
	        SD_InputSamplers_SL s = from_this.samplers;
	        int newIndex =  _samplers_dropdown.options.FindIndex( opt => opt.text==s.selectedSampler_name );
	        if(newIndex == -1){
	            _prefferedSampler_viaLoad = s.selectedSampler_name;
	            return;
	        }
	        _prefferedSampler_viaLoad = "";//found, no longer need to search for it.
	        _samplers_dropdown.value = newIndex;
	    }


	    Coroutine _catalogFetch;

	    void Awake(){
	        if (instance != null) { DestroyImmediate(this); return; };
	        instance = this;
	    }

	    void OnDestroy(){
	        if (_catalogFetch != null && Coroutines_MGR.instance != null)
	            Coroutines_MGR.instance?.StopCoroutine(_catalogFetch);
	        if (ReferenceEquals(instance, this))
	            instance = null;
	    }

	    void Start(){
	        if (_samplers_dropdown != null)
	            _samplers_dropdown.onValueChanged.AddListener(_ => SdAdaptiveModelStack.NotifyUserAdjustedStack());
	        StartCoroutine( EnsureFetchStarted_crtn() );
	        BindAdaptiveHoverTip(SdAdaptiveStackTooltips.Sampler(
	            SD_Neural_Models.instance != null ? SD_Neural_Models.instance.selectedModel_name : ""));
	    }

	    public void BindAdaptiveHoverTip(string message){
	        SdAdaptiveStackTooltips.Bind(
	            _samplers_dropdown != null ? _samplers_dropdown.gameObject : null, message);
	    }

	    IEnumerator EnsureFetchStarted_crtn(){
	        while (Coroutines_MGR.instance == null)
	            yield return null;
	        _catalogFetch = Coroutines_MGR.instance.StartCoroutine( FetchContiniously() );
	    }


	    IEnumerator FetchContiniously(){
        
	        DEBUG_FetchContiniously(0);

	        while (true){
	            if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) {
	                SdDisconnectPlaceholder.ApplyToCatalogDropdowns();
	                yield return new WaitForSeconds(0.211f);
	                continue;
	            }
	            if (!Connection_MGR.is_sd_connected){ 
	                yield return new WaitForSeconds(0.211f); 
	                continue; 
	            }
	            Coroutines_MGR.instance?.StartCoroutine( GetSamplers_crtn() );
	            dropdown_LoadedSavedSampler_maybe();

	            yield return new WaitForSeconds(4f);
	        }
	    }


	    IEnumerator GetSamplers_crtn(){
	        //Don't send network request to webui if rendering, else it seems to stuck it sometimes.
	        if(StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating){ yield break; }

	        DEBUG_GetSamplers(0);
	        UnityWebRequest request = UnityWebRequest.Get(Connection_MGR.A1111_SD_API_URL + "/samplers");
	        try {
	            yield return request.SendWebRequest();
	            if (this == null) yield break;

	            DEBUG_GetSamplers(1);

	            bool isBad =  request.result == UnityWebRequest.Result.ConnectionError;
	                 isBad |= request.result == UnityWebRequest.Result.ProtocolError;
	            if (isBad){
	                DEBUG_GetSamplers(2, request.error);
	                yield break;
	            }
	            string body = request.downloadHandler != null ? request.downloadHandler.text : null;
	            var parsed = SamplersList.CreateFromJSON(body);
	            if (parsed == null || parsed.samplers == null) yield break;
	            _listOfSamplers = parsed;
	            if (_samplers_dropdown == null) yield break;

	            DEBUG_GetSamplers(4, _samplers_dropdown.options.Count.ToString());

	            Populate_DropdownModels();

	            #if SP_VERBOSE_SAMPLERS_DEBUG
	            string msgStr = "";
	            _samplers_dropdown.options.ForEach(opt=> msgStr +=opt.text + "    ");
	            DEBUG_GetSamplers(6, msgStr);
	            #endif
	        } finally {
	            request.Dispose();
	        }
	    }

	    void Populate_DropdownModels(){
	        if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) return;
	        if (_samplers_dropdown == null || _listOfSamplers == null || _listOfSamplers.samplers == null) return;

	        var samplers = _listOfSamplers.samplers;
	        var newOptions = new List<TMP_Dropdown.OptionData>(samplers.Length);
	        for (int i = 0; i < samplers.Length; i++) {
	            var sampler = samplers[i];
	            if (sampler == null) continue;
	            if (string.IsNullOrEmpty(sampler.name)) continue;
	            newOptions.Add(new TMP_Dropdown.OptionData(sampler.name));
	        }
	        bool different =  newOptions.Count != _samplers_dropdown.options.Count;

	        for(int i=0; i<newOptions.Count && !different; ++i){
	            different |= _samplers_dropdown.options[i].text != newOptions[i].text;
	        }

	        if (different){
	            int prevIx = _samplers_dropdown.value;
	            string previousSelection = prevIx >= 0 && prevIx < _samplers_dropdown.options.Count
	                ? _samplers_dropdown.options[prevIx].text : "";
	            DEBUG_GetSamplers(5, previousSelection);
	            using (SdAdaptiveModelStack.SuppressUserAdjust()){
	            _samplers_dropdown.ClearOptions();
	            _samplers_dropdown.AddOptions(newOptions);
	            int newIx = newOptions.FindIndex(opt => opt.text == previousSelection);
	            if(newIx>=0){ _samplers_dropdown.value = newIx; }
	            }
	        }

	        _samplers_dropdown.RefreshShownValue();//refresh text and image of currently shown option.
	    }


	    // If we loaded a project file, maybe we couldn't find required model back then.
	    // So, see if we can find it now, and set dropdown to that value if possible.
	    void dropdown_LoadedSavedSampler_maybe(){
	        bool wantLoaded = string.IsNullOrEmpty(_prefferedSampler_viaLoad) == false;
	        if(!wantLoaded){ return; }
	        int samplerIx = _samplers_dropdown.options.FindIndex( opt => opt.text==_prefferedSampler_viaLoad);
	        if(samplerIx>=0){
	            _prefferedSampler_viaLoad = "";//found, no longer need to search for it.
	            using (SdAdaptiveModelStack.SuppressUserAdjust())
	                _samplers_dropdown.value = samplerIx;
	        }
	    }


	    void DEBUG_FetchContiniously(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_SAMPLERS_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "SD_Samplers::FetchContiniously() started"},
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }


	    void DEBUG_GetSamplers(int KeyIx, string suffix=""){
	        #if SP_VERBOSE_SAMPLERS_DEBUG
	        Dictionary<int, string> dict = new Dictionary<int, string>(){
	            {0, "SD_Samplers::GetSamplers() entered, will send webRequest"},
	            {1, "SD_Samplers::GetSamplers() webrequest yielded"},
	            {2, "SD_Samplers::GetSamplers() webrequest Error: " },
	            {3, "SD_Samplers::GetSamplers() webrequest Success. JSON: " },
	            {4, "SD_Samplers::GetSamplers() _samplers_dropdown.options.Count " },
	            {5, "SD_Samplers::GetSamplers() previouSelection: " },
	            {6, "SD_Samplers::GetSamplers() modelIx: "},
	        };
	        Debug.Log(dict[KeyIx] + suffix);
	        #endif
	    }

	}
}//end namespace
