using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	public class Gen3D_All_ImageInputs_UI : MonoBehaviour{

	    [SerializeField] Toggle _singleImage_toggle;
	    [SerializeField] Toggle _multiImage_toggle;
	    [Space(10)]
	    [SerializeField] Gen3D_MultiImageInput_UI _multiImage;
	    [SerializeField] Gen3D_SingleImageInput_UI _singleImage;

	    public int numImages(){
	        //'_singleImage.gameObject' because script might be on separate go object (always active)
	        if (_singleImage != null && _singleImage.gameObject.activeSelf){
	            return _singleImage.NumImages();
	        }
	        return _multiImage != null ? _multiImage.NumImages() : 0;
	    }

	    public List<string> get_images_asBase64(){
	        if (_singleImage != null && _singleImage.gameObject.activeSelf){
	            return _singleImage.get_images_asBase64();
	        }
	        return _multiImage != null ? _multiImage.get_images_asBase64() : new List<string>();
	    }

	    public bool OnDragAndDropImages(List<string> files, Vector2Int screenCoord){
	        var rectTransf = transform as RectTransform;
        
	        bool multi_on = _multiImage != null && _multiImage.gameObject.activeSelf;
	        bool single_on = _singleImage != null && _singleImage.gameObject.activeSelf;
	        if (!multi_on &&  !single_on){ return false; }

	        Debug.Log("Gen3D_All_ImageInputs_UI checking if can consume");

	        Camera cam = UiCameraFor(transform);
	        if (multi_on && RectTransformUtility.RectangleContainsScreenPoint(_multiImage.transform as RectTransform, screenCoord, cam)){
	            Debug.Log("multi can consume");
	            _multiImage.OnDragAndDroppedTextures(files);
	            return true;
	        }
	        else if (single_on && RectTransformUtility.RectangleContainsScreenPoint(_singleImage.transform as RectTransform, screenCoord, cam)){
	            Debug.Log("single can consume");
	            _singleImage.OnDragAndDroppedTextures(files);
	            return true;
	        }
	        return false;
	    }

	    static Camera UiCameraFor(Transform t){
	        var canvas = t != null ? t.GetComponentInParent<Canvas>() : null;
	        if (canvas == null) return null;
	        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
	        return canvas.worldCamera;
	    }

	    void OnTab_SingleImage(bool isOn){
	        if (!isOn || _singleImage == null || _multiImage == null) { return; }
	        if (_singleImage_toggle != null)
	            _singleImage_toggle.SetIsOnWithoutNotify(true);
	        _singleImage.gameObject.SetActive(true);
	        _multiImage.gameObject.SetActive(false);
	    }

	    void OnTab_MultiImage(bool isOn){
	        if(!isOn || _singleImage == null || _multiImage == null){ return; }
	        if (_multiImage_toggle != null)
	            _multiImage_toggle.SetIsOnWithoutNotify(true);
	        _singleImage.gameObject.SetActive(false);
	        _multiImage.gameObject.SetActive(true);
	    }

	    public void Save(Generate3D_Inputs_SL intoHere, string path_dataFolder){
	        //intoHere.singleImage = new Generate3D_Inputs_singleImage_SL();
	        //intoHere.multiImage  = new Generate3D_Inputs_multiImage_SL();
	        //_singleImage_inputs.Save(intoHere.singleImage, path_dataFolder);
	        //_multiImage_inputs.Save(intoHere.multiImage, path_dataFolder);
	    }

	    public void Load(Generate3D_Inputs_SL fromHere, string path_dataFolder){
	        //_singleImage_inputs.Load(fromHere.singleImage, path_dataFolder);
	        //_multiImage_inputs.Load(fromHere.multiImage, path_dataFolder);
	    }
    
	    void Awake(){
	        if (_singleImage_toggle != null)
	            if (_singleImage_toggle != null) _singleImage_toggle.onValueChanged.AddListener(OnTab_SingleImage);
	        if (_multiImage_toggle != null)
	            if (_multiImage_toggle != null) _multiImage_toggle.onValueChanged.AddListener(OnTab_MultiImage);
	        if (_multiImage != null)
	            OnTab_MultiImage(true);
	    }

	}
}//end namespace
