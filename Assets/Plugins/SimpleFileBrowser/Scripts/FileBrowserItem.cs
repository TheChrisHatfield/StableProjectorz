using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SimpleFileBrowser
{
	public class FileBrowserItem : ListItem, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
#if UNITY_EDITOR || ( !UNITY_ANDROID && !UNITY_IOS )
		, IPointerEnterHandler, IPointerExitHandler
#endif
	{
		#region Constants
		private const float DOUBLE_CLICK_TIME = 0.5f;
		private const float TOGGLE_MULTI_SELECTION_HOLD_TIME = 0.5f;
		#endregion

		#region Variables
		protected FileBrowser fileBrowser;

		[SerializeField]
		private Image background;

		[SerializeField]
		private Image icon;
		public Image Icon { get { return icon; } }

		[SerializeField]
		private Image multiSelectionToggle;

		[SerializeField]
		private TextMeshProUGUI nameText;

		private TextMeshProUGUI dateText;
		private TextMeshProUGUI typeText;
		private TextMeshProUGUI sizeText;
		private bool explorerColumnsReady;

#pragma warning disable 0414
		private bool isSelected, isHidden;
#pragma warning restore 0414

		private UISkin skin;

		private float pressTime = Mathf.Infinity;
		private float prevClickTime;
		#endregion

		#region Properties
		private RectTransform m_transform;
		public RectTransform TransformComponent
		{
			get
			{
				if( m_transform == null )
					m_transform = (RectTransform) transform;

				return m_transform;
			}
		}

		public string Name { get { return nameText.text; } }
		public bool IsDirectory { get; private set; }
		#endregion

		#region Initialization Functions
		public void SetFileBrowser( FileBrowser fileBrowser, UISkin skin )
		{
			this.fileBrowser = fileBrowser;
			OnSkinRefreshed( skin, false );
		}

		public void SetFile( Sprite icon, string name, bool isDirectory )
		{
			SetFile( icon, name, isDirectory, null, null, null );
		}

		/// <summary>
		/// Details columns match Windows Explorer. Null detail strings keep a single-column row
		/// (quick links). Empty strings still show the columns.
		/// </summary>
		public void SetFile( Sprite icon, string name, bool isDirectory, string dateModified, string typeLabel, string sizeLabel )
		{
			this.icon.sprite = icon;
			nameText.text = name;

			IsDirectory = isDirectory;

			bool showDetails = dateModified != null || typeLabel != null || sizeLabel != null;
			if( showDetails )
			{
				EnsureExplorerColumns();
				dateText.gameObject.SetActive( true );
				typeText.gameObject.SetActive( true );
				sizeText.gameObject.SetActive( true );
				dateText.text = dateModified ?? string.Empty;
				typeText.text = typeLabel ?? string.Empty;
				sizeText.text = sizeLabel ?? string.Empty;
				ApplyExplorerDetailStyle();
			}
			else if( explorerColumnsReady )
			{
				dateText.gameObject.SetActive( false );
				typeText.gameObject.SetActive( false );
				sizeText.gameObject.SetActive( false );
			}
		}

		private void EnsureExplorerColumns()
		{
			if( explorerColumnsReady )
				return;

			explorerColumnsReady = true;

			RectTransform nameRt = nameText.rectTransform;
			nameRt.anchorMin = new Vector2( 0f, 0f );
			nameRt.anchorMax = new Vector2( 0.46f, 1f );
			nameRt.offsetMin = new Vector2( 36f, 0f );
			nameRt.offsetMax = new Vector2( -6f, 0f );
			nameText.enableWordWrapping = false;
			nameText.overflowMode = TextOverflowModes.Ellipsis;

			dateText = CreateDetailColumn( "DateModified", 0.46f, 0.68f, TextAlignmentOptions.MidlineLeft );
			typeText = CreateDetailColumn( "Type", 0.68f, 0.84f, TextAlignmentOptions.MidlineLeft );
			sizeText = CreateDetailColumn( "Size", 0.84f, 1f, TextAlignmentOptions.MidlineRight );
		}

		private TextMeshProUGUI CreateDetailColumn( string columnName, float anchorMinX, float anchorMaxX, TextAlignmentOptions alignment )
		{
			GameObject column = new GameObject( columnName, typeof( RectTransform ) );
			column.transform.SetParent( transform, false );

			RectTransform rt = (RectTransform) column.transform;
			rt.anchorMin = new Vector2( anchorMinX, 0f );
			rt.anchorMax = new Vector2( anchorMaxX, 1f );
			rt.offsetMin = new Vector2( 6f, 0f );
			rt.offsetMax = new Vector2( -8f, 0f );
			rt.pivot = new Vector2( 0.5f, 0.5f );

			TextMeshProUGUI label = column.AddComponent<TextMeshProUGUI>();
			label.raycastTarget = false;
			label.enableWordWrapping = false;
			label.overflowMode = TextOverflowModes.Ellipsis;
			label.alignment = alignment;
			label.font = nameText.font;
			label.fontSize = Mathf.Max( 11f, nameText.fontSize - 1f );
			label.color = nameText.color;
			return label;
		}

		private void ApplyExplorerDetailStyle()
		{
			if( !explorerColumnsReady || skin == null )
				return;

			Color color = isSelected ? skin.FileSelectedTextColor : skin.FileNormalTextColor;
			if( isHidden )
				color.a = 0.55f;

			float detailSize = Mathf.Max( 11f, skin.FontSize - 1f );
			ApplyDetailLabel( dateText, color, detailSize );
			ApplyDetailLabel( typeText, color, detailSize );
			ApplyDetailLabel( sizeText, color, detailSize );
		}

		private void ApplyDetailLabel( TextMeshProUGUI label, Color color, float fontSize )
		{
			if( !label )
				return;

			label.color = color;
			label.fontSize = fontSize;
			if( nameText.font != null )
				label.font = nameText.font;
		}
		#endregion

		#region Messages
		private void Update()
		{
			if( fileBrowser.AllowMultiSelection && Time.realtimeSinceStartup - pressTime >= TOGGLE_MULTI_SELECTION_HOLD_TIME )
			{
				// Item is held for a while
				pressTime = Mathf.Infinity;
				fileBrowser.OnItemHeld( this );
			}
		}
		#endregion

		#region Pointer Events
		public void OnPointerClick( PointerEventData eventData )
		{
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL || UNITY_WSA || UNITY_WSA_10_0
			if( eventData.button == PointerEventData.InputButton.Middle )
				return;
			else if( eventData.button == PointerEventData.InputButton.Right )
			{
				FileBrowserQuickLink quickLink = this as FileBrowserQuickLink;
				if( quickLink != null && quickLink.Role == FileBrowserQuickLink.SidebarRole.Pin )
				{
					fileBrowser.ShowSidebarPinMenu( quickLink.TargetPath, eventData.position );
					return;
				}

				// First, select the item
				if( !isSelected )
				{
					prevClickTime = 0f;
					fileBrowser.OnItemSelected( this, false );
				}

				// Then, show the context menu
				fileBrowser.OnContextMenuTriggered( eventData.position );
				return;
			}
#endif

			if( Time.realtimeSinceStartup - prevClickTime < DOUBLE_CLICK_TIME )
			{
				prevClickTime = 0f;
				fileBrowser.OnItemSelected( this, true );
			}
			else
			{
				prevClickTime = Time.realtimeSinceStartup;
				fileBrowser.OnItemSelected( this, false );
			}
		}

		public void OnPointerDown( PointerEventData eventData )
		{
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL || UNITY_WSA || UNITY_WSA_10_0
			if( eventData.button != PointerEventData.InputButton.Left )
				return;
#endif

			pressTime = Time.realtimeSinceStartup;
		}

		public void OnPointerUp( PointerEventData eventData )
		{
#if UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL || UNITY_WSA || UNITY_WSA_10_0
			if( eventData.button != PointerEventData.InputButton.Left )
				return;
#endif

			if( pressTime != Mathf.Infinity )
				pressTime = Mathf.Infinity;
			else if( fileBrowser.MultiSelectionToggleSelectionMode )
			{
				// We have activated MultiSelectionToggleSelectionMode with this press, processing the click would result in
				// deselecting this item since its selected state would be toggled
				eventData.eligibleForClick = false;
			}
		}

#if UNITY_EDITOR || ( !UNITY_ANDROID && !UNITY_IOS )
		public void OnPointerEnter( PointerEventData eventData )
		{
			if( !isSelected )
				background.color = skin.FileHoveredBackgroundColor;
		}
#endif

#if UNITY_EDITOR || ( !UNITY_ANDROID && !UNITY_IOS )
		public void OnPointerExit( PointerEventData eventData )
		{
			if( !isSelected )
				background.color = ( Position % 2 ) == 0 ? skin.FileNormalBackgroundColor : skin.FileAlternatingBackgroundColor;
		}
#endif
		#endregion

		#region Other Events
		public void SetSelected( bool isSelected )
		{
			this.isSelected = isSelected;

			background.color = isSelected ? skin.FileSelectedBackgroundColor : ( ( Position % 2 ) == 0 ? skin.FileNormalBackgroundColor : skin.FileAlternatingBackgroundColor );
			nameText.color = isSelected ? skin.FileSelectedTextColor : skin.FileNormalTextColor;

			if( isHidden )
			{
				Color c = nameText.color;
				c.a = 0.55f;
				nameText.color = c;
			}

			ApplyExplorerDetailStyle();

			if( multiSelectionToggle ) // Quick links don't have multi-selection toggle
			{
				// Don't show multi-selection toggle for folders in file selection mode
				if( fileBrowser.MultiSelectionToggleSelectionMode && ( !IsDirectory || fileBrowser.PickerMode != FileBrowser.PickMode.Files ) )
				{
					if( !multiSelectionToggle.gameObject.activeSelf )
					{
						multiSelectionToggle.gameObject.SetActive( true );

						Vector2 shiftAmount = new Vector2( multiSelectionToggle.rectTransform.sizeDelta.x, 0f );
						icon.rectTransform.anchoredPosition += shiftAmount;
						nameText.rectTransform.anchoredPosition += shiftAmount;
					}

					multiSelectionToggle.sprite = isSelected ? skin.FileMultiSelectionToggleOnIcon : skin.FileMultiSelectionToggleOffIcon;
				}
				else if( multiSelectionToggle.gameObject.activeSelf )
				{
					multiSelectionToggle.gameObject.SetActive( false );

					Vector2 shiftAmount = new Vector2( -multiSelectionToggle.rectTransform.sizeDelta.x, 0f );
					icon.rectTransform.anchoredPosition += shiftAmount;
					nameText.rectTransform.anchoredPosition += shiftAmount;

					// Clicking a file shortly after disabling MultiSelectionToggleSelectionMode does nothing, this workaround fixes that issue
					prevClickTime = 0f;
				}
			}
		}

		public void SetHidden( bool isHidden )
		{
			this.isHidden = isHidden;

			Color c = icon.color;
			c.a = isHidden ? 0.5f : 1f;
			icon.color = c;

			c = nameText.color;
			c.a = isHidden ? 0.55f : ( isSelected ? skin.FileSelectedTextColor.a : skin.FileNormalTextColor.a );
			nameText.color = c;
			ApplyExplorerDetailStyle();
		}

		public void OnSkinRefreshed( UISkin skin, bool isInitialized = true )
		{
			this.skin = skin;

			TransformComponent.sizeDelta = new Vector2( TransformComponent.sizeDelta.x, skin.FileHeight );
			skin.ApplyTo( nameText, isSelected ? skin.FileSelectedTextColor : skin.FileNormalTextColor );
			nameText.enableWordWrapping = false;
			nameText.overflowMode = TextOverflowModes.Ellipsis;
			icon.rectTransform.sizeDelta = new Vector2( icon.rectTransform.sizeDelta.x, -skin.FileIconsPadding );

			if( isInitialized )
				SetSelected( isSelected );
			else
				ApplyExplorerDetailStyle();
		}
		#endregion
	}
}