using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	// Controls buttons for brushing Additively (+) or Negatively (-).
	// Specifically for Generate-3D, erasing backgrounds etc.
	// Because the StableDiffusion-texturing has its own direction buttons.
	public class Gen3D_BrushRibbon_UI_Direction : BrushRibbon_UI_Direction{
    
	    public void Show(){
	        if (_anim != null){
	            _anim.playAutomatically = false;
	            _anim.wrapMode = WrapMode.Once;
	            _anim.gameObject.SetActive(true);
	            if (_anim.isPlaying)
	                _anim.Stop();
	        }

	        if (Cursor_UI.instance != null && _brushAdd_Toggle != null){
	            Cursor_UI.instance?.SetCursorColor(_brushAdd_Toggle.isOn ? Color.white : Color.black );
	        }
	    }

	    public void Hide(){
	        if (_anim != null){ _anim.gameObject.SetActive(false); }
	    }

	    void OnBrushStrokeEnd(){
	        if (_anim == null){ return; }
	        bool wasLooping = _anim.wrapMode == WrapMode.Loop || _anim.wrapMode == WrapMode.PingPong
	            || (_anim.wrapMode == WrapMode.Default && _anim.clip != null
	                && (_anim.clip.wrapMode == WrapMode.Loop || _anim.clip.wrapMode == WrapMode.PingPong));
	        _anim.playAutomatically = false;
	        _anim.wrapMode = WrapMode.Once;
	        if (wasLooping && _anim.isPlaying)
	            _anim.Stop();
	        if (_anim.isPlaying) return;
	        _anim.Play(); //little bouncing animation, so that user can see that they are painting negatively or positively.
	    }

	    void OnUpdateDirection_Toggle(Toggle toggle, bool isOn){
	        if(!isOn){ return; } //toggles are in a mutually-exclusive group, so care only if ON.
	        // Don't allow if we are currently dragging on the screen, painting.
	        // Brush stroke must remain of the same color until the mouse button is released.
	        if(Background_Painter.instance != null && Background_Painter.instance._isPainting){ return; }

	        bool isPositive =  toggle == _brushAdd_Toggle;
	        Cursor_UI.instance?.SetCursorColor( isPositive? Color.white : Color.black );
	        BrushRibbon_UI_Direction.RaiseDirectionToggleChanged();
	    }


	    protected override void Awake(){
	        base.Awake();
	        if (_brushErase_Toggle != null){
	            _brushErase_Toggle.gameObject.SetActive(true);//begin as erasing (more convenient)
	            _brushErase_Toggle.onValueChanged.AddListener((isOn) => OnUpdateDirection_Toggle(_brushErase_Toggle, isOn));
	        }
	        if (_brushAdd_Toggle != null){
	            _brushAdd_Toggle.onValueChanged.AddListener((isOn) => OnUpdateDirection_Toggle(_brushAdd_Toggle, isOn));
	        }

	        Background_Painter.Act_OnPaintStrokeEnd += OnBrushStrokeEnd;
	    }

	    protected override void Start()
	    {
	        base.Start();
	        if (Cursor_UI.instance != null && _brushAdd_Toggle != null)
	            Cursor_UI.instance?.SetCursorColor(_brushAdd_Toggle.isOn? Color.white : Color.black );
	    }

	    void OnDestroy(){
	        Background_Painter.Act_OnPaintStrokeEnd -= OnBrushStrokeEnd;
	    }
	}
}//end namespace
