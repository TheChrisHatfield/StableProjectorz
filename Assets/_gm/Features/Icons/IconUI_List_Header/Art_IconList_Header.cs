using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;


namespace spz {

	public class Art_IconList_Header : MonoBehaviour{
	    [Space(10)]
	    [SerializeField] Button _import_button;//to import textures from user's directory. Also, hovering it activates slide-out panel.
	    [Tooltip("Import selected image file(s) into a new paint layer (Paint tab). Only shown on ART tab.")]
	    [SerializeField] Button _importToLayer_button;

	    [SerializeField] Button _loadFromFile_uv_button;//to import usual texture that wraps around model, from directory.
	    [SerializeField] Button _loadFromFile_normals_button; //to import Normals-map texture from directory.
	    [SerializeField] Button _loadFromFile_projection_button;//to import Projection-image from directory.

	    [SerializeField] Button _importBG_fromFile_button;
	    [SerializeField] Button _importBG_normals_fromFile_button;
	    [SerializeField] Button _importBG_from_currView_button;

	    [SerializeField] SlideOut_Widget_UI _customTex_slideOut;
	    [Space(10)]
	    [SerializeField] Button _BakeAO_button;
	    [SerializeField] SlideOut_Widget_UI _bakeAO_optionsSlideOut;
	    [SerializeField] ButtonToggle_UI _BakeAO_withBlur_button;//ambient occlusion (with smoothing)
	    [SerializeField] ButtonToggle_UI _BakeAO_darkerBelow_button;//ambient occlusion (more dark underneath the object).
	    [SerializeField] Button _StopBakeAO_button; //can be shown instead of bakeAO.
	    [Space(10)]
	    [SerializeField] Button _del_AllIcons_button;
	    [SerializeField] Button _del_HiddenIcons_button;
	    [SerializeField] Button _del_NotSelectedIcons_button;
	    [Space(10)]
	    [SerializeField] Button _merge_all_button; //for merging all layers into single png
	    [SerializeField] Animation _merge_all_anim;
	    [Space(10)]
	    [SerializeField] Button _headerSettings_button;
	    [SerializeField] SlideOut_Widget_UI _headerSettings_optionsSlideOut;
	    [SerializeField] NumIconsPerRow_Button _numIconsPerRow_button;

	    public Action<GenerationData_Kind> onImport_CustomImageButton { get; set; }
	    public Action onImport_BG_fromCurrView { get; set; }

	    public Action<int> onNumIconsPerRow_button { get; set; }
	    public Action onDel_AllIcons { get; set; }
	    public Action onDel_HiddenIcons{ get; set; }
	    public Action onDel_NonSelectedIcons { get; set; }
	    public Action onMerge_all_icons { get; set; } //to collapse into a single png. This frees up memory.
	    public Action onImportToLayerButton { get; set; }

	    IconsUI_List _myList;
    
	    public void OnPulsate_MergeAll_Button(bool isPulsate){
	        if (_merge_all_anim == null) return;
	        if(_merge_all_anim.isPlaying==isPulsate){ return; }
	        _merge_all_anim.transform.localScale = Vector3.one;
	        if(isPulsate && (StableDiffusion_Hub.instance == null || StableDiffusion_Hub.instance._generating==false)){ 
	            _merge_all_anim.Play();
	        }else {
	            _merge_all_anim.Stop();
	        }
	    } 

	    void OnImportTextureFromFile_Hover() => _customTex_slideOut?.Toggle_if_Different(true);
    
	    void OnBakeAmbientOcclusion_ButtonStartHover() => _bakeAO_optionsSlideOut?.Toggle_if_Different(true); 

	    void OnBakeAmbientOcclusion_Button(){
	        Toggle_BakeAO_buttons(false);
	        AmbientOcclusionBake_Args args = new AmbientOcclusionBake_Args{
	            withBlur    =  _BakeAO_withBlur_button != null && _BakeAO_withBlur_button.isPressed,
	            darkerBelow =  _BakeAO_darkerBelow_button != null && _BakeAO_darkerBelow_button.isPressed,
	        };
	        AmbientOcclusion_Baker.instance?.BakeAO( args,  (isSuccess)=>Toggle_BakeAO_buttons(true) );
	    }


	    void Toggle_BakeAO_buttons(bool isShow){
	        if(_bakeAO_optionsSlideOut != null && _bakeAO_optionsSlideOut.isShowing){ _bakeAO_optionsSlideOut.Toggle_if_Different(false); }
	        if (_StopBakeAO_button != null) _StopBakeAO_button.gameObject.SetActive(!isShow);
	        if (_BakeAO_button != null) _BakeAO_button.gameObject.SetActive(isShow);
	    }


	    void OnStopBakeAmbientOcclusion_Button() => AmbientOcclusion_Baker.instance?.InterruptBake();


	    void OnHeaderSettings_ButtonHover(bool isStoppedHover){
	        if(_headerSettings_optionsSlideOut == null){ return; }
	        if(isStoppedHover){ return; }
	        _headerSettings_optionsSlideOut.Toggle_if_Different(true); 
	    }


	    public void Save(IconsList_Header_SL here){
	        if (here == null) return;
	        if (_numIconsPerRow_button != null) here.numIcons_inGrid = _numIconsPerRow_button._num;
	        if (_BakeAO_withBlur_button != null) here.bakeAO_withBlur = _BakeAO_withBlur_button.isPressed;
	        if (_BakeAO_darkerBelow_button != null) here.bakeAO_shineAbove = _BakeAO_darkerBelow_button.isPressed;
	        var sl_as_bg  = here as ArtBG_IconsList_Header_SL;
	        var sl_as_art = here as Art2D_IconsList_Header_SL;
	    }

	    public void Load(IconsList_Header_SL sl){
	        if (sl == null) return;
	        _numIconsPerRow_button?.Press_Manually(sl.numIcons_inGrid);//updates its text and will invoke our callback.
	        _BakeAO_withBlur_button?.ForceSameValueAs( sl.bakeAO_withBlur );
	        _BakeAO_darkerBelow_button?.ForceSameValueAs( sl.bakeAO_shineAbove );
	    }

	    static void WireClick(Button button, UnityEngine.Events.UnityAction action) {
	        if (button != null && action != null) button.onClick.AddListener(action);
	    }

	    void Awake(){
	        Init_ImportButtons();
	        var bakeHover = _BakeAO_button != null ? _BakeAO_button.GetComponent<MouseHoverSensor_UI>() : null;
	        if (bakeHover != null)
	            bakeHover.onSurfaceEnter += (cursor)=> OnBakeAmbientOcclusion_ButtonStartHover();
	        WireClick(_BakeAO_button, OnBakeAmbientOcclusion_Button);
	        WireClick(_StopBakeAO_button, OnStopBakeAmbientOcclusion_Button);

	        var settingsHover = _headerSettings_button != null ? _headerSettings_button.GetComponent<MouseHoverSensor_UI>() : null;
	        if (settingsHover != null) {
	            settingsHover.onSurfaceEnter += (cursor)=>OnHeaderSettings_ButtonHover(isStoppedHover:false);
	            settingsHover.onSurfaceExit  += (cursor)=>OnHeaderSettings_ButtonHover(isStoppedHover:true);
	        }

	        WireClick(_merge_all_button, ()=>onMerge_all_icons?.Invoke());
	        WireClick(_del_AllIcons_button, ()=>onDel_AllIcons?.Invoke());
	        WireClick(_del_HiddenIcons_button, ()=>onDel_HiddenIcons?.Invoke());
	        WireClick(_del_NotSelectedIcons_button, ()=>onDel_NonSelectedIcons?.Invoke());
	        if (_numIconsPerRow_button != null)
	            _numIconsPerRow_button.onNumPerRow_changed +=  (num)=>onNumIconsPerRow_button?.Invoke(num);
	    }

	    void Init_ImportButtons(){
	        WireClick(_import_button, ()=>onImport_CustomImageButton?.Invoke(GenerationData_Kind.UvTextures_FromFile));
	        var importHover = _import_button != null ? _import_button.GetComponent<MouseHoverSensor_UI>() : null;
	        if (importHover != null)
	            importHover.onSurfaceEnter += (cursor)=> OnImportTextureFromFile_Hover();

	        //uv, projections:
	        WireClick(_loadFromFile_uv_button, ()=>onImport_CustomImageButton?.Invoke(GenerationData_Kind.UvTextures_FromFile));
	        WireClick(_loadFromFile_normals_button, ()=>onImport_CustomImageButton?.Invoke(GenerationData_Kind.UvNormals_FromFile));
	        WireClick(_loadFromFile_projection_button, ()=> onImport_CustomImageButton?.Invoke(GenerationData_Kind.SD_ProjTextures));

	        //bgs:
	        WireClick(_importBG_fromFile_button, ()=>onImport_CustomImageButton?.Invoke(GenerationData_Kind.SD_Backgrounds));
	        WireClick(_importBG_from_currView_button, ()=> onImport_BG_fromCurrView?.Invoke());
	        WireClick(_importBG_normals_fromFile_button, ()=> onImport_CustomImageButton?.Invoke(GenerationData_Kind.BgNormals_FromFile));

	        //enable/disable:
	        _myList = GetComponentInParent<IconsUI_List>();
	        bool isForBG = (_myList as ArtBG_IconsUI_List) != null;

	        if (_importBG_fromFile_button != null) _importBG_fromFile_button.gameObject.SetActive(isForBG);
	        if (_importBG_from_currView_button != null) _importBG_from_currView_button.gameObject.SetActive(isForBG);
	        if (_importBG_normals_fromFile_button != null) _importBG_normals_fromFile_button.gameObject.SetActive(isForBG);

	        if (_loadFromFile_uv_button != null) _loadFromFile_uv_button.gameObject.SetActive( !isForBG );
	        if (_loadFromFile_normals_button != null) _loadFromFile_normals_button.gameObject.SetActive( !isForBG );
	        if (_loadFromFile_projection_button != null) _loadFromFile_projection_button.gameObject.SetActive( !isForBG );
	        if (_importToLayer_button != null)
	        {
	            _importToLayer_button.gameObject.SetActive(!isForBG);
	            _importToLayer_button.onClick.RemoveAllListeners();
	            _importToLayer_button.onClick.AddListener(() => onImportToLayerButton?.Invoke());
	        }

	        int numButtons = isForBG ? 3 : 3;
	        var slideout_rtf = _customTex_slideOut != null ? _customTex_slideOut.transform as RectTransform : null;
	        if (slideout_rtf != null)
	            slideout_rtf.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, numButtons*40);
	    }


	    void OnDestroy(){
	        if (_import_button != null) _import_button.onClick.RemoveAllListeners();
	        if (_importToLayer_button != null) _importToLayer_button.onClick.RemoveAllListeners();
	    }

	}
}//end namespace
