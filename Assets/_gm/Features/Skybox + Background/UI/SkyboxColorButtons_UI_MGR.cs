using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;


namespace spz {

	// allows to select color for the Bottom and the Top of the skybox, via UI buttons.
	// Also, has a few buttons as pressets, to quickly assign uniform color to both the Bottom and Top.
	public class SkyboxColorButtons_UI_MGR : MonoBehaviour{
	    public static SkyboxColorButtons_UI_MGR instance { get; private set; } = null;

	    [SerializeField] Button _preset_clear_button;//for choosing clear background color (for txt2Img)
	    [SerializeField] Image _preset_clear_image;
	    [Space(10)]
	    [SerializeField] Button _preset_white_button;
	    [SerializeField] Image _preset_white_image;
	    [Space(10)]
	    [SerializeField] Button _preset_gray_button;
	    [SerializeField] Image _preset_gray_image;
	    [Space(10)]
	    [SerializeField] Button _preset_black_button;
	    [SerializeField] Image _preset_blackimage;
    
	    //for setting the actual current colors of the background
	    [Space(10)]
	    [SerializeField] Button _bot_button;
	    [SerializeField] Image _bot_image;
	    [Space(10)]
	    [SerializeField] Button _top_button;
	    [SerializeField] Image _top_image;

	    [Space(10)]
	    [SerializeField] Button _copy_to_top_button;
    

	    void OnPresetButton(Color col){//presets always set the color to both Top and Bottom:
	        OnColorChanged(isTop: false, col);
	        OnColorChanged(isTop: true, col);
	    }

	    void OnButton_CopyToTop(){
	        if (_bot_image == null) return;
	        OnColorChanged(isTop:true, _bot_image.color);
	    }


	    void OnColorChanged(bool isTop, Color newColor){
	        if(SkyboxBackground_MGR.instance == null){ return; }//scenes are probably still loading

	        SkyboxBackground_MGR.instance.SetTopOrBottomColor(isTop, newColor);
	        Image img = isTop ? _top_image : _bot_image;
	        if (img == null || _preset_clear_image == null) {
	            if (img != null && newColor != Color.clear) {
	                img.color = newColor;
	                img.sprite = null;
	            }
	            return;
	        }
	        if(newColor == Color.clear){
	            img.color  = _preset_clear_image.color;
	            img.sprite = _preset_clear_image.sprite;
	        }else{
	            img.color = newColor;
	            img.sprite = null;
	            //not clear color. Ensure the other part isn't clear any more either:
	            DropClearPreset(_top_image, isTop:true);
	            DropClearPreset(_bot_image, isTop:false);
	        }//end if newColor not clear
	    }

	    void DropClearPreset(Image img, bool isTop) {
	        if (img == null || _preset_clear_image == null) return;
	        if (img.sprite != _preset_clear_image.sprite) return;
	        img.color = Color.black;
	        img.sprite = null;
	        SkyboxBackground_MGR.instance?.SetTopOrBottomColor(isTop, img.color);
	    }

	    static Color SavedSkyColor(Image img, Image clearPreset) {
	        if (img == null) return Color.clear;
	        if (clearPreset != null && img.sprite == clearPreset.sprite) return Color.clear;
	        return img.color;
	    }


	    void OnButton_BottomOrTop(bool isTop){
	        Button button = isTop ? _top_button : _bot_button;
	        Image image   = isTop ? _top_image : _bot_image;
	        if (button == null || image == null) return;
	        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
	        MouseWorkbench_Zone.instance?.ShowAtScreenCoord(screenPoint, image.color, 
	                                                    c=>OnColorChanged(isTop, c), 
	                                                    MouseWorkbench_Zone.ShowPreference.RightOfCursor );
	    }


	    public void Save(StableProjectorz_SL spz){
	        if (spz == null) return;
	        spz.skyboxColorButtons = new SkyboxColorButtons_UI_SL();
	        spz.skyboxColorButtons.color_bot = SavedSkyColor(_bot_image, _preset_clear_image);
	        spz.skyboxColorButtons.color_top = SavedSkyColor(_top_image, _preset_clear_image);
	    }

	    public void Load(StableProjectorz_SL spz){
	        if (spz == null || spz.skyboxColorButtons == null) return;
	        OnColorChanged(isTop:false, spz.skyboxColorButtons.color_bot);
	        OnColorChanged(isTop:true,  spz.skyboxColorButtons.color_top);
	    }


	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;
	        if (_preset_clear_button != null)
	            _preset_clear_button.onClick.AddListener(()=> OnPresetButton(Color.clear)); //enables txt2image
	        if (_preset_white_button != null)
	            _preset_white_button.onClick.AddListener(()=>OnPresetButton(Color.white));
	        if (_preset_gray_button != null)
	            _preset_gray_button.onClick.AddListener( ()=>OnPresetButton(Color.gray) );
	        if (_preset_black_button != null)
	            _preset_black_button.onClick.AddListener(()=>OnPresetButton(Color.black));

	        if (_copy_to_top_button != null)
	            _copy_to_top_button.onClick.AddListener(OnButton_CopyToTop);

	        if (_bot_button != null)
	            _bot_button.onClick.AddListener( ()=>OnButton_BottomOrTop(isTop:false) );
	        if (_top_button != null)
	            _top_button.onClick.AddListener( ()=>OnButton_BottomOrTop(isTop:true) );
	    }

	    void Start(){
	        // begin with Text-to-Image, by using clear color for the skybox.
	        // (and we have no backgrounds icon initially)
	        OnPresetButton(Color.clear);
	    }
	}
}//end namespace
