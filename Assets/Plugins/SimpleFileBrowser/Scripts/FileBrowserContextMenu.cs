using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SimpleFileBrowser
{
	public class FileBrowserContextMenu : MonoBehaviour
	{
		[SerializeField]
		private FileBrowser fileBrowser;

		[SerializeField]
		private RectTransform rectTransform;

		[SerializeField]
		private Button selectAllButton;
		[SerializeField]
		private Button deselectAllButton;
		[SerializeField]
		private Button createFolderButton;
		[SerializeField]
		private Button deleteButton;
		[SerializeField]
		private Button renameButton;

		[SerializeField]
		private GameObject selectAllButtonSeparator;

		[SerializeField]
		private LayoutElement[] allButtonLayoutElements;
		[SerializeField]
		private TextMeshProUGUI[] allButtonTexts;
		[SerializeField]
		private Image[] allButtonSeparators;

		[SerializeField]
		private float minDistanceToEdges = 10f;

		private Button pinToQuickAccessButton;
		private bool pinButtonCreated;
		private string shownPinPath;

		private void Awake()
		{
			selectAllButton.onClick.AddListener( OnSelectAllButtonClicked );
			deselectAllButton.onClick.AddListener( OnDeselectAllButtonClicked );
			createFolderButton.onClick.AddListener( OnCreateFolderButtonClicked );
			deleteButton.onClick.AddListener( OnDeleteButtonClicked );
			renameButton.onClick.AddListener( OnRenameButtonClicked );
		}

		private void EnsurePinToQuickAccessButton()
		{
			if ( pinButtonCreated ) return;
			pinButtonCreated = true;
			GameObject clone = Instantiate( createFolderButton.gameObject, createFolderButton.transform.parent );
			clone.name = "PinToQuickAccessButton";
			pinToQuickAccessButton = clone.GetComponent<Button>();
			pinToQuickAccessButton.onClick.RemoveAllListeners();
			pinToQuickAccessButton.onClick.AddListener( OnPinToQuickAccessClicked );
			TextMeshProUGUI label = clone.GetComponentInChildren<TextMeshProUGUI>( true );
			if ( label != null ) label.text = "Pin to quick access";
			clone.transform.SetAsLastSibling();
			pinToQuickAccessButton.gameObject.SetActive( false );
		}

		private void RefreshPinQuickAccessButtonLabel()
		{
			if ( pinToQuickAccessButton == null ) return;
			TextMeshProUGUI label = pinToQuickAccessButton.GetComponentInChildren<TextMeshProUGUI>( true );
			if ( label != null )
				label.text = FileBrowser.IsPathInFavorites( shownPinPath ) ? "Remove from quick pin" : "Pin to quick access";
		}

		private void OnPinToQuickAccessClicked()
		{
			Hide();
			FileBrowser.ToggleFavoritePath( shownPinPath );
		}

		internal void Show( bool selectAllButtonVisible, bool deselectAllButtonVisible, bool deleteButtonVisible, bool renameButtonVisible, Vector2 position, bool isMoreOptionsMenu, string pinPath )
		{
			selectAllButton.gameObject.SetActive( selectAllButtonVisible );
			deselectAllButton.gameObject.SetActive( deselectAllButtonVisible );
			deleteButton.gameObject.SetActive( deleteButtonVisible );
			renameButton.gameObject.SetActive( renameButtonVisible );
			selectAllButtonSeparator.SetActive( !deselectAllButtonVisible );

			EnsurePinToQuickAccessButton();
			shownPinPath = pinPath;
			if ( pinToQuickAccessButton != null )
			{
				bool showPin = !string.IsNullOrEmpty( pinPath );
				pinToQuickAccessButton.gameObject.SetActive( showPin );
				if ( showPin )
					RefreshPinQuickAccessButtonLabel();
			}

			rectTransform.anchoredPosition = position;
			gameObject.SetActive( true );

			if( isMoreOptionsMenu )
				rectTransform.pivot = Vector2.one;
			else
			{
				// Find the optimal pivot value
				LayoutRebuilder.ForceRebuildLayoutImmediate( rectTransform );

				Vector2 size = rectTransform.sizeDelta;
				Vector2 canvasSize = fileBrowser.rectTransform.sizeDelta;

				// Take canvas' Pivot into consideration
				Vector2 positionOffset = canvasSize;
				positionOffset.Scale( fileBrowser.rectTransform.pivot );
				position += positionOffset;

				// Try bottom-right corner first
				Vector2 cornerPos = position + new Vector2( size.x + minDistanceToEdges, -size.y - minDistanceToEdges );
				if( cornerPos.x <= canvasSize.x && cornerPos.y >= 0f )
					rectTransform.pivot = new Vector2( 0f, 1f );
				else
				{
					// Try bottom-left corner
					cornerPos = position - new Vector2( size.x + minDistanceToEdges, size.y + minDistanceToEdges );
					if( cornerPos.x >= 0f && cornerPos.y >= 0f )
						rectTransform.pivot = Vector2.one;
					else
					{
						// Try top-right corner
						cornerPos = position + new Vector2( size.x + minDistanceToEdges, size.y + minDistanceToEdges );
						if( cornerPos.x <= canvasSize.x && cornerPos.y <= canvasSize.y )
							rectTransform.pivot = Vector2.zero;
						else
						{
							// Use top-left corner
							rectTransform.pivot = new Vector2( 1f, 0f );
						}
					}
				}
			}
		}

		internal void Hide()
		{
			gameObject.SetActive( false );
		}

		internal void RefreshSkin( UISkin skin )
		{
			rectTransform.GetComponent<Image>().color = skin.ContextMenuBackgroundColor;

			deselectAllButton.image.color = skin.ContextMenuBackgroundColor;
			selectAllButton.image.color = skin.ContextMenuBackgroundColor;
			createFolderButton.image.color = skin.ContextMenuBackgroundColor;
			deleteButton.image.color = skin.ContextMenuBackgroundColor;
			renameButton.image.color = skin.ContextMenuBackgroundColor;

			for( int i = 0; i < allButtonLayoutElements.Length; i++ )
				allButtonLayoutElements[i].preferredHeight = skin.RowHeight + 1;

			for( int i = 0; i < allButtonTexts.Length; i++ )
				skin.ApplyTo( allButtonTexts[i], skin.ContextMenuTextColor );

			for( int i = 0; i < allButtonSeparators.Length; i++ )
				allButtonSeparators[i].color = skin.ContextMenuSeparatorColor;

			if( pinToQuickAccessButton != null )
			{
				pinToQuickAccessButton.image.color = skin.ContextMenuBackgroundColor;
				LayoutElement le = pinToQuickAccessButton.GetComponent<LayoutElement>();
				if( le != null ) le.preferredHeight = skin.RowHeight + 1;
				RefreshPinQuickAccessButtonLabel();
				TextMeshProUGUI pinText = pinToQuickAccessButton.GetComponentInChildren<TextMeshProUGUI>( true );
				if( pinText != null ) skin.ApplyTo( pinText, skin.ContextMenuTextColor );
			}
		}

		private void OnSelectAllButtonClicked()
		{
			Hide();
			fileBrowser.SelectAllFiles();
		}

		private void OnDeselectAllButtonClicked()
		{
			Hide();
			fileBrowser.DeselectAllFiles();
		}

		private void OnCreateFolderButtonClicked()
		{
			Hide();
			fileBrowser.CreateNewFolder();
		}

		private void OnDeleteButtonClicked()
		{
			Hide();
			fileBrowser.DeleteSelectedFiles();
		}

		private void OnRenameButtonClicked()
		{
			Hide();
			fileBrowser.RenameSelectedFile();
		}
	}
}