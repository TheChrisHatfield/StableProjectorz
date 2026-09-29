using System;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	//helps the 'BrushRibbon_UI' component.
	// Only deals with and represents the small button
	// that can clear current mask (or color mask) to a zero value.
	public class BrushRibbon_UI_DeleteButton : MonoBehaviour{

	    [SerializeField] BrushRibbon_UI _rib;
	    [Space(10)]
	    [SerializeField] Button _button;
	    [SerializeField] GameObject _icon_go;
	    [SerializeField] GameObject _confirmText_go;


	    float _confirmBy_time;
	    public static Action onClicked { get; set; }

	    public Button Button => _button;
	    public Transform IconRoot => _icon_go != null ? _icon_go.transform : (_button != null ? _button.transform : transform);


	    public void DeleteFromCode(){
	        onClicked?.Invoke();
	        _confirmBy_time = 0;
	    }

	    void OnButtonPressed(){
	        if(Time.time < _confirmBy_time){
	            Viewport_StatusText.instance?.ShowStatusText("Press Ctrl+E to delete easier :)", false, 4, false);
	            onClicked?.Invoke();
	            _confirmBy_time = 0;
	        }else{ 
	            _confirmBy_time = Time.time+1;
	        }
	    }

	    void Update(){
	        if (_button == null || _button.gameObject.activeSelf == false){ return; }

	        if (_confirmText_go != null)
	            _confirmText_go.SetActive( Time.time < _confirmBy_time );
	        if (_icon_go != null)
	            _icon_go.SetActive( Time.time >= _confirmBy_time );

	        if(KeyMousePenInput.isSomeInputFieldActive()){ return; }
	        bool cmd_or_shift =   KeyMousePenInput.isKey_CtrlOrCommand_pressed() || KeyMousePenInput.isKey_Shift_pressed();
	        if(cmd_or_shift  &&  Input.GetKeyDown(KeyCode.E) ){
	            DeleteFromCode();
	        }
	    }


	    void Awake(){
	        if (_button != null)
	            _button.onClick.AddListener(OnButtonPressed);
	    }

	}
}//end namespace
