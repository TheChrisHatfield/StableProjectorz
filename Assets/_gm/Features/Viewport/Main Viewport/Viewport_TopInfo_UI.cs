using System.Collections.Generic;
using UnityEngine;
using TMPro;
using System.Text;

namespace spz {

	public class Viewport_TopInfo_UI : MonoBehaviour {
	    public static Viewport_TopInfo_UI instance{ get; private set; } = null;

	    [SerializeField] TextMeshProUGUI _currProj_cam_text;
	    [SerializeField] TextMeshProUGUI _curr_3D_Obj_text;

	    public void ShowTextProjCamera(int cameraIx, string generationGUID, int curr_artIx_ofCamera){
	        if (_currProj_cam_text == null){ return; }
	        _currProj_cam_text.text = "Camera " +cameraIx + "\t\t"+ generationGUID + "\t\tart " + curr_artIx_ofCamera;
	    }

	    public void UpdateInfo(){
	        if (_curr_3D_Obj_text == null){ return; }
	        if (ModelsHandler_3D.instance == null){
	            _curr_3D_Obj_text.text = "";
	            return;
	        }
	        StringBuilder sb = new StringBuilder();
	        string wholeModelName = ModelsHandler_3D.instance.currModelRootGO_name();
	        sb.AppendLine(wholeModelName);
	        IReadOnlyList<SD_3D_Mesh> selected = ModelsHandler_3D.instance.selectedMeshes;
	        if (selected != null){
	            for (int i = 0; i < selected.Count; i++){
	                if (selected[i] == null){ continue; }
	                sb.AppendLine("\t" + selected[i].name);
	            }
	        }

	        _curr_3D_Obj_text.text = sb.ToString();
	    }


	    void Awake(){
	        if(instance != null){  DestroyImmediate(this.gameObject); return;  }
	        instance = this;
	        if (_currProj_cam_text != null){ _currProj_cam_text.text = ""; }
	    }

	}
}//end namespace
