using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace spz {

	//sits on the UI, has blutton which opens the catalog panel.
	public class Gen3D_Catalogue_Open_UI : MonoBehaviour
	{
	    const string InvitationHubButtonName = "DownloadManager_Invitation";
	    const float InvitationButtonGap = 8f;

	    [SerializeField] Button _openCatalogue_button;
	    [SerializeField] Button _openDownloads_button;
	    [SerializeField] GameObject _catalogueInvitation_go;

	    void Awake(){
	        if(_catalogueInvitation_go != null){ _catalogueInvitation_go.SetActive(true); }

	        EventsBinder.Bind_Clickable_to_event("Gen3D_Catalogue:Open", _openCatalogue_button);
	        EnsureDownloadsButton();
	        SpzUiThemeOps.ThemeChanged += ApplyDownloadsTheme;
	        ApplyDownloadsTheme();
	    }

	    void OnEnable(){
	        EnsureDownloadsButton();
	        ApplyDownloadsTheme();
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyDownloadsTheme;
	        if(_openDownloads_button != null){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloads_button.transform);
	        }
	    }

	    void EnsureDownloadsButton(){
	        if(_openDownloads_button == null){
	            _openDownloads_button = FindInvitationHubButton();
	        }
	        if(_openDownloads_button == null){
	            _openDownloads_button = SpawnInvitationHubButton();
	        }
	        WireDownloadsButton(_openDownloads_button);
	        PlaceUnderCatalogue();
	    }

	    Button FindInvitationHubButton(){
	        Transform[] roots = {
	            _openCatalogue_button != null ? _openCatalogue_button.transform.parent : null,
	            _catalogueInvitation_go != null ? _catalogueInvitation_go.transform : null,
	            transform,
	        };
	        for(int i = 0; i < roots.Length; i++){
	            if(roots[i] == null){ continue; }
	            var t = roots[i].Find(InvitationHubButtonName) ?? roots[i].Find("Downloads_Hub");
	            if(t == null){ continue; }
	            var btn = t.GetComponent<Button>();
	            if(btn == null){ btn = t.gameObject.AddComponent<Button>(); }
	            return btn;
	        }
	        return null;
	    }

	    Button SpawnInvitationHubButton(){
	        if(_openCatalogue_button == null){ return null; }
	        Transform host = _openCatalogue_button.transform.parent;
	        if(host == null){ return null; }
	        var catImg = _openCatalogue_button.GetComponent<Image>();
	        var go = new GameObject(InvitationHubButtonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
	        go.layer = _openCatalogue_button.gameObject.layer;
	        go.transform.SetParent(host, false);
	        var face = go.GetComponent<Image>();
	        face.raycastTarget = true;
	        if(catImg != null && catImg.sprite != null){
	            face.sprite = catImg.sprite;
	            face.type = catImg.type;
	            face.pixelsPerUnitMultiplier = catImg.pixelsPerUnitMultiplier;
	            face.color = catImg.color;
	        } else {
	            face.color = new Color(1f, 0.966f, 0.947f, 1f);
	        }
	        var btn = go.GetComponent<Button>();
	        btn.targetGraphic = face;
	        btn.navigation = new Navigation{ mode = Navigation.Mode.None };
	        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
	        labelGo.transform.SetParent(go.transform, false);
	        var lrt = labelGo.GetComponent<RectTransform>();
	        lrt.anchorMin = Vector2.zero;
	        lrt.anchorMax = Vector2.one;
	        lrt.offsetMin = Vector2.zero;
	        lrt.offsetMax = Vector2.zero;
	        var tmp = labelGo.AddComponent<TextMeshProUGUI>();
	        MatchInvitationTypeface(tmp);
	        tmp.text = "Download Manager";
	        tmp.alignment = TextAlignmentOptions.Center;
	        tmp.enableWordWrapping = false;
	        tmp.overflowMode = TextOverflowModes.Ellipsis;
	        tmp.raycastTarget = false;
	        return btn;
	    }

	    /// <summary>Same point size / font as the authored catalogue pill (prefab is 20pt).</summary>
	    void MatchInvitationTypeface(TextMeshProUGUI tmp){
	        if(tmp == null){ return; }
	        var srcTmp = _openCatalogue_button != null
	            ? _openCatalogue_button.GetComponentInChildren<TextMeshProUGUI>(true)
	            : null;
	        if(srcTmp != null && srcTmp.font != null){
	            tmp.font = srcTmp.font;
	            tmp.fontSharedMaterial = srcTmp.fontSharedMaterial;
	            tmp.color = srcTmp.color;
	            tmp.fontStyle = srcTmp.fontStyle;
	            tmp.enableAutoSizing = false;
	            tmp.fontSize = srcTmp.fontSize > 1f ? srcTmp.fontSize : 20f;
	            tmp.characterSpacing = srcTmp.characterSpacing;
	        } else if(TMP_Settings.defaultFontAsset != null){
	            tmp.font = TMP_Settings.defaultFontAsset;
	            tmp.enableAutoSizing = false;
	            tmp.fontSize = 20f;
	            tmp.color = new Color(0.191f, 0.191f, 0.191f, 1f);
	        }
	    }

	    void WireDownloadsButton(Button btn){
	        if(btn == null){ return; }
	        btn.onClick.RemoveListener(OnOpenDownloads);
	        btn.onClick.AddListener(OnOpenDownloads);
	        btn.interactable = true;
	        var img = btn.GetComponent<Image>();
	        if(img != null){
	            img.raycastTarget = true;
	            btn.targetGraphic = img;
	        }
	        var tipUi = btn.GetComponent<CanShowTooltip_UI>() ?? btn.gameObject.AddComponent<CanShowTooltip_UI>();
	        tipUi.set_overrideMessage("Open Download Manager to see downloads, start a generator, or uninstall one.");
	        ApplyDownloadsTheme();
	    }

	    /// <summary>
	    /// Hang a matching pill under catalogue. Do not move catalogue or grow the invitation
	    /// band (spec R9 — hub must not rewrite that pane).
	    /// </summary>
	    void PlaceUnderCatalogue(){
	        if(_openDownloads_button == null || _openCatalogue_button == null){ return; }
	        var catRt = _openCatalogue_button.transform as RectTransform;
	        var dmRt = _openDownloads_button.transform as RectTransform;
	        if(catRt == null || dmRt == null){ return; }
	        Transform host = catRt.parent;
	        if(host == null){ return; }
	        if(dmRt.parent != host){ dmRt.SetParent(host, false); }
	        dmRt.anchorMin = catRt.anchorMin;
	        dmRt.anchorMax = catRt.anchorMax;
	        dmRt.pivot = catRt.pivot;
	        dmRt.sizeDelta = catRt.sizeDelta;
	        float h = catRt.rect.height > 1f ? catRt.rect.height : catRt.sizeDelta.y;
	        if(h < 1f){ h = 40f; }
	        dmRt.anchoredPosition = new Vector2(
	            catRt.anchoredPosition.x,
	            catRt.anchoredPosition.y - h - InvitationButtonGap);
	        dmRt.SetAsLastSibling();
	        var dmTmp = _openDownloads_button.GetComponentInChildren<TextMeshProUGUI>(true);
	        if(dmTmp != null && !SpzUiThemeOps.ShouldRecolorBoundChrome){
	            MatchInvitationTypeface(dmTmp);
	        }
	    }

	    void ApplyDownloadsTheme(){
	        if(_openDownloads_button == null){ return; }
	        if(!SpzUiThemeOps.ShouldRecolorBoundChrome){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloads_button.transform);
	            var restored = _openDownloads_button.GetComponentInChildren<TextMeshProUGUI>(true);
	            MatchInvitationTypeface(restored);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if(t == null){ return; }
	        var img = _openDownloads_button.GetComponent<Image>();
	        if(img != null){ SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.controlBg); }
	        SpzUiThemeOps.ApplyBoundChromeSelectable(_openDownloads_button, t.controlBg, t.accent);
	        var tmp = _openDownloads_button.GetComponentInChildren<TextMeshProUGUI>(true);
	        if(tmp != null){
	            var srcTmp = _openCatalogue_button != null
	                ? _openCatalogue_button.GetComponentInChildren<TextMeshProUGUI>(true)
	                : null;
	            float pt = srcTmp != null ? srcTmp.fontSize : tmp.fontSize;
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, pt);
	        }
	    }

	    void OnOpenDownloads(){
	        var hub = DownloadManager2.EnsureExists();
	        Gen3D_Catalogue_UI.instance?.AttachLandedRowsToHub();
	        hub.OpenDock();
	    }

	    void LateUpdate(){
	        //hide open-catalog-button as soon as we know about some sliders / inputs that a 3D generator receives via JSON.
	        bool anyInputs_known = false;
	        if (Gen3D_MGR.instance != null){ anyInputs_known = Gen3D_MGR.instance.any_known_inputs;}
	        if (_catalogueInvitation_go != null)
	            _catalogueInvitation_go.SetActive(!anyInputs_known);
	        bool showInvite = _catalogueInvitation_go == null || _catalogueInvitation_go.activeSelf;
	        if(_openDownloads_button != null
	           && _openDownloads_button.gameObject.activeSelf != showInvite){
	            _openDownloads_button.gameObject.SetActive(showInvite);
	        }
	        if(showInvite){
	            PlaceUnderCatalogue();
	        }
	    }
	}
}//end namespace
