using UnityEngine;
using UnityEngine.UI;

namespace spz {

	public class SD_Seed_Input_UI : MonoBehaviour{
	    [SerializeField] IntegerInputField _intInput;
	    [SerializeField] Button _randomize_button;

	    public int recentVal => _intInput != null ? _intInput.recentVal : -1;

	    private void Start(){
	        if (_randomize_button == null) return;
	        _randomize_button.onClick.AddListener(OnRandomizeButton);
	    }

	    void OnRandomizeButton(){
	        if (_intInput == null) return;
	        _intInput.SetValueWithoutNotify("-1");
	    }
	}
}//end namespace
