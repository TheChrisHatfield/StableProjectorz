using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace spz {

	public class CircleSlider_Snapping_UI : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IEndDragHandler,
	                                        IDragHandler, IInitializePotentialDragHandler, IEventSystemHandler
	{
	    [SerializeField] Image _fillImage = null;
	    [SerializeField] TextMeshProUGUI _text = null;
	    [SerializeField] IntegerInputField _int_input;
	    [SerializeField] FloatInputField _float_input;
	    [SerializeField] float _sensitivity = 10;
	    [SerializeField]
	    [Tooltip("Multiplies horizontal stylus drag only (mouse unchanged). Higher = reach min/max with less hand travel. Tune per instance (e.g. brush size dial) in the Inspector.")]
	    [Min(0.25f)]
	    float _penStylusDragGain = 2f;
	    [SerializeField] string _prefix = "";
	    [SerializeField] float _min = 1f;
	    [SerializeField] float _max = 100f;
	    [SerializeField] float _default = 512f;
	    [SerializeField] float _increment = 0.5f;
	    [SerializeField] int _decimalPlaces = 1;
	    [SerializeField] RightMouseClickListener_UI _rightMouseClickListener;
	    [SerializeField] Transform _scaleAffectsSinsitiv_optional;

	    bool _valueNeverChangedYet = true;
	    public UnityEvent onPressedDown { get; } = new UnityEvent();
	    public UnityEvent<float> onValueChanged { get; } = new UnityEvent<float>();
	    public bool isInteractable { get; set; } = true;
	    /// <summary>True while the pointer/pen is dragging this dial (Live must not fight a size edit).</summary>
	    public bool IsDragging => _isDragging;
	    /// <summary>Any ribbon/workflow CircleSlider is being dragged — silo brush paint from that mouse movement.</summary>
	    public static bool IsDraggingAny => _activeDragCount > 0;
	    static int _activeDragCount;

	    bool _isDragging = false;
	    float _value;

	    public float value{ get{ return _value; } set { _value=value;}  }
	    public float min { get{ return _min; }  set{ _min = value; }  }
	    public float max { get{ return _max; }  set{ _max = value; }  }
	    public float defaultVal{ get{ return _default; }  set { _default = value; }}

	    // Accumulates small mouse movements for improved responsiveness
	    float _accumulatedDelta = 0f;
	    /// <summary>Pointer/pen/touch delta from OnDrag (pixels). Used so slider works with tablet and touch, not just mouse.</summary>
	    float _accumulatedPointerDeltaX = 0f;

	    void Awake(){
	        // Setting default value.
	        // important to do in Awake! Unlike Start, Awake is called even if our GO is disabled.
	        if (_valueNeverChangedYet){ _value = _default; }
	    }

	    void Start(){
	        _int_input?.onValidInput.AddListener(OnInputFieldEndEdit); // Add listener for when user finishes editing
	        _float_input?.onValidInput.AddListener(OnFloatFieldEndEdit);
	        _rightMouseClickListener.OnRightClick += () => { SetValue(_default); };
	        // Initialize text and slider value
	        if (_valueNeverChangedYet){
	            _value = _default;
	            SetSliderValue(_default, false);
	        }
	        UpdateFillAmount();
	        UpdateText();
	    }

	    void OnDisable(){
	        SetDragging(false);
	        _accumulatedPointerDeltaX = 0f;
	        _accumulatedDelta = 0f;
	    }

	    void OnDestroy(){
	        SetDragging(false);
	    }

	    void SetDragging(bool dragging) {
	        if (_isDragging == dragging) return;
	        _isDragging = dragging;
	        if (dragging)
	            _activeDragCount++;
	        else
	            _activeDragCount = Mathf.Max(0, _activeDragCount - 1);
	    }

	    public void OnPointerDown(PointerEventData eventData){
	        if (!isInteractable) { return; }
	        // Middle/right are reserved (e.g. reset on RMB). Pen/touch primary contact must not be rejected
	        // because some runtimes do not map tip to InputButton.Left the same way as mouse.
	        if (eventData.button == PointerEventData.InputButton.Right || eventData.button == PointerEventData.InputButton.Middle)
		        return;
	        SetDragging(true);
	        onPressedDown?.Invoke();
	    }

	    //empty, needed to prevent event from propagating to scroll rect etc (parent) from here.
	    public void OnBeginDrag(PointerEventData eventData) { }
	    public void OnEndDrag(PointerEventData eventData) { }
	    public void OnDrag(PointerEventData eventData)
	    {
		    if (!_isDragging || !isInteractable) return;
		    float sensit = _sensitivity;
		    if (_scaleAffectsSinsitiv_optional != null) sensit /= _scaleAffectsSinsitiv_optional.localScale.x;
		    _accumulatedPointerDeltaX += eventData.delta.x * sensit * 0.01f;
	    }
	    public void OnInitializePotentialDrag(PointerEventData eventData) { }

	    void Update(){
	        if(_isDragging && isInteractable){
	            float sensit = _sensitivity;
	            if (_scaleAffectsSinsitiv_optional != null) sensit /= _scaleAffectsSinsitiv_optional.localScale.x;
	            // Detect mouse / pen / touch each frame so drag keeps working after the pointer
	            // leaves the small ribbon dial (legacy Input Manager mouse axis is dead here).
	            _accumulatedDelta += ResolveHorizontalDragDelta(sensit);

	            float normalizedValue = Mathf.InverseLerp(_min, _max, _value);
	            float newNormalizedValue = normalizedValue + _accumulatedDelta * 0.01f;
	            newNormalizedValue = Mathf.Clamp01(newNormalizedValue);

	            float snappedNormalizedValue = SnapToIncrement(newNormalizedValue, _increment / (_max-_min));

	            // Update value only when change is significant (at least half an increment)
	            float elapsed =  Mathf.Abs(snappedNormalizedValue - normalizedValue);
	            bool isSufficient =  elapsed >= _increment / (_max-_min) * 0.5f;
	            if (isSufficient){
	                float newValue = Mathf.Lerp(_min, _max, snappedNormalizedValue);
	                SetValue(newValue);
	                _accumulatedDelta = 0f; // Reset accumulated delta after updating
	            }
	        }
	        if(KeyMousePenInput.isLMBreleasedThisFrame() || (_isDragging && !isInteractable)){
	            SetDragging(false);
	            _accumulatedDelta = 0f;
	            _accumulatedPointerDeltaX = 0f;
	        }
	    }

	    /// <summary>
	    /// Same device priority as <see cref="KeyMousePenInput.delta_while_LMBpressed"/>: pen wins,
	    /// then mouse, then EventSystem OnDrag (touch). Mouse/pen read Input System deltas so the
	    /// dial tracks off-widget; OnDrag is not added on those frames (would double-apply).
	    /// </summary>
	    float ResolveHorizontalDragDelta(float sensit) {
	        if (Pen.current != null && (Pen.current.tip.isPressed || Pen.current.eraser.isPressed)) {
	            _accumulatedPointerDeltaX = 0f;
	            return Pen.current.delta.ReadValue().x * sensit * 0.01f * _penStylusDragGain;
	        }
	        if (Mouse.current != null && Mouse.current.leftButton.isPressed) {
	            _accumulatedPointerDeltaX = 0f;
	            return Mouse.current.delta.ReadValue().x * sensit * 0.01f;
	        }
	        float fromPointer = _accumulatedPointerDeltaX;
	        _accumulatedPointerDeltaX = 0f;
	        return fromPointer;
	    }

	    void SetValue(float value){
	        SetSliderValue(value, true);
	    }

	    public void SetSliderValue(float value, bool invokeCallback){
	        value = Mathf.Clamp(value, _min, _max);
	        _value = value;
	        UpdateFillAmount();
	        UpdateText();
	        if (invokeCallback) { onValueChanged?.Invoke(_value); }
	        _valueNeverChangedYet = false;
	    }

	    void UpdateFillAmount(){
	        float fillAmount = Mathf.InverseLerp(_min, _max, _value);
	        _fillImage.fillAmount = fillAmount;
	    }

	    void UpdateText(){
	        if (_text == null) return;
	        string format = "F" + _decimalPlaces;
	        string inputText = _value.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
	        _text.text = _prefix + inputText;
	    }

	    /// <summary>
	    /// Nomad: radial fill color only — no solid-square outer box. Value is reverse-out (textPrimary).
	    /// Never flatten the fill into SolidRect — that caused circular/bullseye overlay soup.
	    /// Outer plate hide must not leave zero raycast Graphics (IPointerDown dies; CFG/steps/rethink/CN dials).
	    /// </summary>
	    public void ApplyThemeTokens(Color fillAccent, Color textPrimary) {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            return;
	        }
	        var tokens = SpzUiThemeOps.Active;
	        // Before hiding Simple outer plates — disabled Images drop preferred size and HUE (Filled)
	        // steals ChildForceExpand width → elliptical dials on art icon options.
	        SpzUiThemeOps.EnsureCircleDialSquareLayout(this);
	        // Invisible stretch face so EventSystem still delivers IPointer* after outer plate is hidden.
	        Image hitFace = EnsureDialPointerHitFace();
	        // Hide outer plate/box Images — dial + number only (user litmus: no charcoal square cell).
	        foreach (var img in GetComponentsInChildren<Image>(true)) {
	            if (img == null || img == _fillImage) continue;
	            if (img == hitFace) continue;
	            if (img.type == Image.Type.Filled) continue;
	            string n = img.gameObject.name ?? "";
	            if (n == "MonolithLineIcon" || n == "MonolithActiveBar" || n == "BoundChromeHitFace")
	                continue;
	            SpzUiThemeOps.SnapshotAuthoredGraphicForTheme(img);
	            SpzUiThemeOps.HideAuthoredGraphicForTheme(img);
	        }
	        // Mute accent so the radial fill is not a near-white glare under the value.
	        Color fill = Color.Lerp(fillAccent, tokens.controlBg, 0.28f);
	        fill.a = 1f;
	        if (_fillImage != null) {
	            SpzUiThemeOps.ApplyBoundChromeGraphic(_fillImage, fill); // Filled type: color only (no flatten)
	            // Secondary hit path if authored fill already raycasted the ring.
	            _fillImage.raycastTarget = true;
	        }
	        if (_text != null) {
	            // Always reverse-out on the dark app chrome — never dark ink (boxes are gone; fill is a ring).
	            // DialValue zeroes Nomad tracking so multi-digit CFG/steps stay inside the ring.
	            SpzUiThemeOps.ApplyBoundChromeDialValueTmp(_text, textPrimary, 16f);
	            _text.raycastTarget = false;
	            _text.enabled = true;
	        }
	    }

	    /// <summary>
	    /// Prefab dials often raycast via the outer plate Image. Nomad hides that plate — leave a
	    /// transparent <c>BoundChromeHitFace</c> so IPointerDown/Drag still reach this component (gen dials litmus).
	    /// </summary>
	    Image EnsureDialPointerHitFace() {
	        Transform existing = SpzUiThemeOps.FindDirectChildIncludingInactive(transform, "BoundChromeHitFace");
	        Image face = existing != null ? existing.GetComponent<Image>() : null;
	        if (face == null) {
	            var go = new GameObject("BoundChromeHitFace", typeof(RectTransform));
	            go.transform.SetParent(transform, false);
	            go.transform.SetAsFirstSibling();
	            var rt = go.GetComponent<RectTransform>();
	            rt.anchorMin = Vector2.zero;
	            rt.anchorMax = Vector2.one;
	            rt.pivot = new Vector2(0.5f, 0.5f);
	            rt.anchoredPosition = Vector2.zero;
	            rt.sizeDelta = Vector2.zero;
	            rt.offsetMin = Vector2.zero;
	            rt.offsetMax = Vector2.zero;
	            face = go.AddComponent<Image>();
	            go.AddComponent<SpzUiThemeSyntheticHitFace>();
	            face.sprite = UiRuntimeSprites.SolidRect;
	            face.type = Image.Type.Simple;
	            face.preserveAspect = false;
	            var ignore = go.AddComponent<LayoutElement>();
	            ignore.ignoreLayout = true;
	        }
	        else {
	            var ignore = face.GetComponent<LayoutElement>();
	            if (ignore == null)
	                ignore = face.gameObject.AddComponent<LayoutElement>();
	            ignore.ignoreLayout = true;
	        }
	        face.color = new Color(1f, 1f, 1f, 0f);
	        face.enabled = true;
	        face.raycastTarget = true;
	        face.gameObject.SetActive(true);
	        return face;
	    }

	    float SnapToIncrement(float value, float increment){
	        return Mathf.Round(value / increment) * increment;
	    }

	    void OnInputFieldEndEdit(int inputVal){
	        inputVal = (int)Mathf.Clamp((float)inputVal, _min, _max);
	        SetSliderValue((float)inputVal, true);
	        _valueNeverChangedYet = false;
	    }

	    void OnFloatFieldEndEdit(float inputVal){
	        inputVal = Mathf.Clamp(inputVal, _min, _max);
	        SetSliderValue((float)inputVal, true);
	        _valueNeverChangedYet = false;
	    }
	}
}//end namespace
