using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace spz {

	public class Art3D_IconsUI_List : MonoBehaviour{

	    [SerializeField] ArtBG_IconsUI_List _bgList;
	    [SerializeField] protected DraggableItems_Grid_UI _draggableItemsGrid;
	    [Space(10)]
	    [SerializeField] Icon3D_UI _icon3d_PREFAB;

	    Dictionary<IconUI,Icon3D_UI> _artIconTo3DIcon =  new Dictionary<IconUI,Icon3D_UI>(256);
	    List<IconUI> _iconsToRemove = new List<IconUI>(32);
	    List<IconUI> _iconsToAdd = new List<IconUI>(32);


	    void Start(){
	        //remove placeholder icons that were used during Unity editor:
	        int numChildren = _draggableItemsGrid.transform.childCount;
	        for(int i=0; i<numChildren; ++i){
	            var icon = _draggableItemsGrid.transform.GetChild(i).GetComponent<Icon3D_UI>();
	            if(icon == null){ continue; }
	            icon.DestroySelf(); 
	        }
	        SpzUiThemeOps.ThemeChanged += ApplyArt3dListChromeThemeTokens;
	        ApplyArt3dListChromeThemeTokens();
	    }

	    void OnDestroy() {
	        SpzUiThemeOps.ThemeChanged -= ApplyArt3dListChromeThemeTokens;
	    }

	    /// <summary>Themes 3D icon list shell only — not per-icon domain colors.</summary>
	    void ApplyArt3dListChromeThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            if (_draggableItemsGrid != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_draggableItemsGrid.transform);
	            SpzUiThemeOps.RefreshScaledLayoutGroupsUnder(transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if (_draggableItemsGrid != null) {
	            var gridImg = _draggableItemsGrid.GetComponent<UnityEngine.UI.Image>();
	            if (gridImg != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(gridImg, t.panelBg);
	            foreach (var lg in _draggableItemsGrid.GetComponentsInChildren<UnityEngine.UI.LayoutGroup>(true)) {
	                if (lg.GetComponentInParent<Icon3D_UI>() != null) continue;
	                SpzUiThemeOps.ApplyScaledLayoutGroup(lg);
	            }
	        }
	        // Outer panelBg owned by CommandRibbon_UI — skip dual root tint (Art/CN/mesh litmus).
	    }

	    void Update(){
	        Ensure_1_icon_per_1_bgIcon();
	    }


	    void Ensure_1_icon_per_1_bgIcon(){
	        List<IconUI> currentIcons = _bgList.allMyIcons();

	        // Clear the temporary lists
	        _iconsToRemove.Clear();
	        _iconsToAdd.Clear();

	        // Find icons to remove
	        foreach (var kvp in _artIconTo3DIcon){
	            if (!currentIcons.Contains(kvp.Key)){
	                _iconsToRemove.Add(kvp.Key);
	            }
	        }
	        // Find icons to add
	        foreach (var icon in currentIcons){
	            if (!_artIconTo3DIcon.ContainsKey(icon)){
	                _iconsToAdd.Add(icon);
	            }
	        }
	        // Remove old icons
	        foreach (var oldIcon in _iconsToRemove){
	            if (_artIconTo3DIcon.TryGetValue(oldIcon, out Icon3D_UI icon3D)){
	                icon3D.DestroySelf();
	                _artIconTo3DIcon.Remove(oldIcon);
	            }
	        }
	        // Add new icons
	        foreach (var newIcon in _iconsToAdd){
	            Icon3D_UI new3DIcon = CreateNew_3DIcon(newIcon);
	            if (new3DIcon != null)
	                _artIconTo3DIcon.Add(newIcon, new3DIcon);
	        }
	    }


	    Icon3D_UI CreateNew_3DIcon(IconUI iconBG){
	        if (iconBG == null || _draggableItemsGrid == null || _icon3d_PREFAB == null) return null;

	        List<DraggableItem_GridSquare_UI> squares = _draggableItemsGrid.SpawnSquares(1);
	        if (squares == null || squares.Count == 0) return null;
	        List<DraggableItem_UI> dragItems = new List<DraggableItem_UI>();

	        float pcnt = _draggableItemsGrid.cellSize_pcntOfGrid;
	        Vector2 cellSize_px = Mathf.Abs(pcnt) > 0.0001f
	            ? _draggableItemsGrid.cellSize_px / (pcnt / 0.5f)
	            : _draggableItemsGrid.cellSize_px;
	        cellSize_px +=  Vector2.one * 2; //2 pixels wider (this helps to cover gaps/imprecisions between icons)
	                                         //icon prefab has -2 pixels on visual-element so it cancel-out visually 
        
	        var icon3d = GameObject.Instantiate(_icon3d_PREFAB);
	        if (icon3d == null) return null;
	        var iconRectTransf = icon3d.transform as RectTransform;
	        if (iconRectTransf == null){
	            UnityEngine.Object.Destroy(icon3d.gameObject);
	            return null;
	        }
	        iconRectTransf.anchorMin = Vector2.one * 0.5f;
	        iconRectTransf.anchorMax = Vector2.one * 0.5f;
	        iconRectTransf.sizeDelta = cellSize_px;
	        icon3d.transform.SetParent(squares[0].transform);//AFTER the rectTranfs vals were updated (while parent was null)

	        var itm = icon3d.GetComponent<DraggableItem_UI>();
	        if (itm == null){
	            UnityEngine.Object.Destroy(icon3d.gameObject);
	            return null;
	        }
	        dragItems.Add(itm);

	        itm.Init(squares[0], dragItems, squares);

	        icon3d.OnAfterInstantiated(iconBG);
	        return icon3d;
	    }
	}
}//end namespace
