using TMPro;
using UnityEngine;
using UnityEngine.UI;


namespace spz {

	//sits on the UI, has blutton which opens the catalog panel.
	public class Gen3D_Catalogue_Open_UI : MonoBehaviour
	{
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
	        ApplyDownloadsTheme();
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyDownloadsTheme;
	        if(_openDownloads_button != null){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloads_button.transform);
	        }
	    }

	    void EnsureDownloadsButton(){
	        if(_openDownloads_button != null){
	            _openDownloads_button.onClick.RemoveListener(OnOpenDownloads);
	            _openDownloads_button.onClick.AddListener(OnOpenDownloads);
	            ApplyDownloadsTheme();
	            return;
	        }
	        if(_openCatalogue_button == null){ return; }
	        var srcRt = _openCatalogue_button.GetComponent<RectTransform>();
	        var go = new GameObject("Downloads_Hub", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
	        go.layer = _openCatalogue_button.gameObject.layer;
	        Transform host = _catalogueInvitation_go != null
	            ? _catalogueInvitation_go.transform.parent
	            : _openCatalogue_button.transform.parent;
	        go.transform.SetParent(host, false);
	        var rt = go.GetComponent<RectTransform>();
	        rt.sizeDelta = srcRt != null ? srcRt.sizeDelta : new Vector2(120f, 32f);
	        if(srcRt != null){
	            rt.anchorMin = srcRt.anchorMin;
	            rt.anchorMax = srcRt.anchorMax;
	            rt.pivot = srcRt.pivot;
	            rt.anchoredPosition = srcRt.anchoredPosition + new Vector2(0f, -ProjectUiScale.Space(5));
	        }
	        go.GetComponent<Image>().color = new Color(0.93f, 0.86f, 0.74f, 1f);
	        _openDownloads_button = go.GetComponent<Button>();
	        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
	        labelGo.transform.SetParent(go.transform, false);
	        var lrt = labelGo.GetComponent<RectTransform>();
	        lrt.anchorMin = Vector2.zero;
	        lrt.anchorMax = Vector2.one;
	        lrt.offsetMin = Vector2.zero;
	        lrt.offsetMax = Vector2.zero;
	        var tmp = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        if(TMPro.TMP_Settings.defaultFontAsset != null){ tmp.font = TMPro.TMP_Settings.defaultFontAsset; }
	        tmp.text = "Downloads";
	        tmp.alignment = TMPro.TextAlignmentOptions.Center;
	        tmp.fontSize = 14f;
	        tmp.color = new Color(0.18f, 0.12f, 0.16f, 1f);
	        tmp.raycastTarget = false;
	        _openDownloads_button.onClick.AddListener(OnOpenDownloads);
	        ApplyDownloadsTheme();
	    }

	    void ApplyDownloadsTheme(){
	        if(_openDownloads_button == null){ return; }
	        if(!SpzUiThemeOps.ShouldRecolorBoundChrome){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloads_button.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if(t == null){ return; }
	        var img = _openDownloads_button.GetComponent<Image>();
	        if(img != null){ SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.controlBg); }
	        SpzUiThemeOps.ApplyBoundChromeSelectable(_openDownloads_button, t.controlBg, t.accent);
	        var tmp = _openDownloads_button.GetComponentInChildren<TextMeshProUGUI>(true);
	        if(tmp != null){
	            SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, tmp.fontSize);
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
	    }
	}
}//end namespace
