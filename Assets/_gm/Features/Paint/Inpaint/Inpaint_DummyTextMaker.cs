using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace spz {

	// Prepares a 2d texture that contains text.
	// Describes which inpainting type we are using (Original, Latent Nothing, etc).
	// This texture can then be presented inside the viewport, as additional info.
	public class Inpaint_DummyTextMaker : MonoBehaviour{
	    public static Inpaint_DummyTextMaker instance { get; private set; } = null;
	    [SerializeField] List<TextMeshProUGUI> _text; // Drag your text element here
	    [SerializeField] List<TextMeshProUGUI> _number; // Drag your text element here
	    [SerializeField] Camera _cam;

	    RenderTexture _renderTex;
	    public RenderTexture GetRenderTex_ref(){ return _renderTex; }

	    string _words = "Re-Do";


	    void Update(){
	        if (_cam == null
	            || MainViewport_UI.instance == null
	            || WorkflowRibbon_UI.instance == null
	            || SD_WorkflowOptionsRibbon_UI.instance == null) {
	            if (_cam != null) _cam.enabled = false;
	            return;
	        }
	        _cam.enabled = MainViewport_UI.instance.showing == MainViewport_UI.Showing.UsualView
	                       && WorkflowRibbon_UI.instance.isMode_using_img2img();
        
	        float decimalValue = SD_WorkflowOptionsRibbon_UI.instance.denoisingStrength;
	        int intVal = Mathf.RoundToInt(100*decimalValue);

	        if (_text != null){
	            for (int i = 0; i < _text.Count; i++){
	                if (_text[i] != null){ _text[i].text = ""; }
	            }
	        }
	        if (_number != null){
	            for (int i = 0; i < _number.Count; i++){
	                if (_number[i] != null){ _number[i].text = intVal.ToString(); }
	            }
	        }
	    }

	    void Awake(){
	        if(instance !=null){ DestroyImmediate(this); return; }
	        instance = this;
	        _renderTex = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32, 0);
	        TextureTools_SPZ.ClearRenderTexture(_renderTex, Color.black);
	        _renderTex.wrapMode = TextureWrapMode.Repeat;

	        if (_cam == null){ return; }
	        _cam.targetTexture = _renderTex;
	        _cam.clearFlags = CameraClearFlags.SolidColor;
	        _cam.backgroundColor = Color.black;
	    }

	    void OnDestroy(){
	        if (_cam != null){ _cam.targetTexture = null; }
	        TextureTools_SPZ.Dispose_RT(ref _renderTex, isTemporary:false);
	    }
	}
}//end namespace
