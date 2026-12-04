using System.Collections;
using UnityEngine.UI;
using UnityEngine;

namespace spz {

	//shown to the User when the program starts, unless "don't show on startup" is ticked.
	public class WelcomeScreenCMD_MGR : MonoBehaviour{

	    [SerializeField] Canvas _canvas;
	    [SerializeField] RectTransform _popupTransform;
	    [SerializeField] ButtonToggle_UI _dontShowOnStartup;
	    [SerializeField] Button _ok_Button;
	    [SerializeField] Animator _anim;
	    [SerializeField] NonDrawingGraphic _blockAnyClicks_surface;
	    [Space(10)]
	    [SerializeField] Button _howToOpen_button;
	    [SerializeField] CanvasGroup _howToOpen_canvGroup;
	    [SerializeField] Button _howToOpen_backSurface;

	    Coroutine _onHowToOpen_crtn = null;

	    public static bool _isShowing { get; private set; } = false;


	    void Show(float delay=0){
	        StartCoroutine( Show_crtn(delay) );
	    }


	    IEnumerator Show_crtn(float delay=0){
	        _isShowing = true;

	        if (delay>0){  yield return new WaitForSeconds(delay);  }
        
	        _canvas.gameObject.SetActive(true);//entire canvas, which holds panel too.
	        _anim.SetTrigger("show");

	        _blockAnyClicks_surface.gameObject.SetActive(true);//to prevent accidental click-away.
	        yield return new WaitForSeconds(0.6f);
	        _blockAnyClicks_surface.gameObject.SetActive(false);
	    }


	    IEnumerator ShrinkSelf_AndDisable(float dur=0.8f){
	        while (true){//keep waiting until animation enters the Hide state.
	            var stateInfo = _anim.GetCurrentAnimatorStateInfo(0);
	            if(stateInfo.IsName("Hide")){ break; }
	            yield return null; 
	        }

	        float startTime = Time.unscaledTime;
	        while(true){
	            float elapsed = Time.unscaledTime - startTime;
            
	            var stateInfo  = _anim.GetCurrentAnimatorStateInfo(0);
	            if( stateInfo.normalizedTime>0.999f || elapsed>3){ break; }
	            yield return null;
	        }
	        _canvas.gameObject.SetActive(false);//entire canvas, which holds panel too
	        _isShowing = false;
	    }//end()


    
	    // Stable across version bumps so a release like 2.5 does not re-force this tip.
	    // Default 1 = don't show: matches Settings → Show Black box default (off / hidden).
	    const string DontShowPrefsKey = "cmdDontShowOnStartup";

	    void OnDontShowOnStartupToggle(bool isTicked){
	        PlayerPrefs.SetInt(DontShowPrefsKey, isTicked?1:0);
	    }


	    void Awake(){
	        int isDontShowPressed = PlayerPrefs.GetInt(DontShowPrefsKey, defaultValue:1);
	        _dontShowOnStartup.SetValueWithoutNotify( isDontShowPressed==1 );
	        _dontShowOnStartup.onClick += OnDontShowOnStartupToggle;

	        // Only disable canvas if it is not this GameObject (otherwise we disable ourselves and the Show coroutine never runs; black box quick guide would never appear on EXE launch)
	        if (_canvas != null && _canvas.gameObject != gameObject)
	            _canvas.gameObject.SetActive(false);

	        bool hidden = DisablePanel_ifDontShowOnStartup();
	        // Tip explains the visible Black box — do not auto-popup while that console is hidden (default).
	        bool blackBoxVisible = LaunchWebUIBatFile.PrefsWantShowExternalProcessWindows();
	        if (!hidden && blackBoxVisible){ Show(delay:1.5f); }

	        _ok_Button.onClick.AddListener( OnConfirmButton );
	        _howToOpen_button.onClick.AddListener( OnHowToOpenButton );
	        _howToOpen_backSurface.onClick.AddListener( OnHowToOpen_BackSurfaceClicked );
	    }

    
	    bool DisablePanel_ifDontShowOnStartup(){
	        int isDontShow = PlayerPrefs.GetInt(DontShowPrefsKey, defaultValue:1);
	        if(isDontShow>0){
	            // Do not disable when canvas is this GameObject (would disable the manager and break future Show() calls)
	            if (_canvas != null && _canvas.gameObject != gameObject)
	                _canvas.gameObject.SetActive(false);
	            return true;
	        }
	        return false;
	    }


	    void OnConfirmButton(){
	        _anim.SetTrigger("hide");
	        StartCoroutine(ShrinkSelf_AndDisable());
	        WelcomeScreenNovices_MGR.instance?.Show(delay:0);
	    }

    
	    //if user clicked "CMD didn't open" button - show them panel with instructions.
	    void OnHowToOpenButton(){
	        _howToOpen_canvGroup.gameObject.SetActive(true);
	        _howToOpen_canvGroup.alpha = 0;
	        if(_onHowToOpen_crtn != null){ StopCoroutine(_onHowToOpen_crtn); }
	        _onHowToOpen_crtn = StartCoroutine( OnHowToOpen_fade_crtn(finalAlpha:1) );
	    }

	    void OnHowToOpen_BackSurfaceClicked(){
	        if(_onHowToOpen_crtn != null){ StopCoroutine(_onHowToOpen_crtn); }
	        _onHowToOpen_crtn = StartCoroutine( OnHowToOpen_fade_crtn(finalAlpha:0) );
	    }


	    IEnumerator OnHowToOpen_fade_crtn(float finalAlpha, float dur=0.2f){
	        float startAlpha = _howToOpen_canvGroup.alpha;
	        float startTime = Time.time;
	        while (true){
	            float elapsed01 = (Time.time - startTime) / dur;
	            elapsed01 = Mathf.Clamp01(elapsed01);
	            _howToOpen_canvGroup.alpha = Mathf.Lerp(startAlpha, finalAlpha, elapsed01);
	            if(elapsed01 == 1.0f){ break; }
	            yield return null;
	        }
	        if(finalAlpha == 0){ _howToOpen_canvGroup.gameObject.SetActive(false); }
	        _onHowToOpen_crtn = null;
	    }



	}
}//end namespace
