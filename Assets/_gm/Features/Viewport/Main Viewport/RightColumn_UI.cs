using UnityEngine;

namespace spz {

	// Represents a large portion of UI on the right of the Viewport.
	// Parent of several other tabs, such as art icons, meshes and controlnets.
	public class RightColumn_UI : MonoBehaviour
	{
		void Update(){
			if (Global_Skeleton_UI.instance == null) return;
			Global_Skeleton_UI.instance?.Place_onto_RightColumn(transform as RectTransform);
		}
	}
}//end namespace
