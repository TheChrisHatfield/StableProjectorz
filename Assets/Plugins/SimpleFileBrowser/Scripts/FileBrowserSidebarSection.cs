using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SimpleFileBrowser
{
	/// <summary>Collapsible sidebar heading. The chevron points right when closed and down when open.</summary>
	public class FileBrowserSidebarSection : MonoBehaviour, IPointerClickHandler
	{
		public bool Expanded = true;
		public bool Collapsible = true;
		public Action OnToggled;

		private Image chevron;
		private TextMeshProUGUI label;

		public void Build( string title, TMP_FontAsset font, Color textColor, float rowHeight )
		{
			RectTransform row = gameObject.GetComponent<RectTransform>();
			if( row == null )
				row = gameObject.AddComponent<RectTransform>();
			row.sizeDelta = new Vector2( row.sizeDelta.x, rowHeight );

			Image hit = gameObject.GetComponent<Image>();
			if( hit == null )
				hit = gameObject.AddComponent<Image>();
			hit.color = new Color( 0f, 0f, 0f, 0.04f );
			hit.raycastTarget = true;

			GameObject arrowGo = new GameObject( "Chevron", typeof( RectTransform ), typeof( CanvasRenderer ), typeof( Image ) );
			arrowGo.transform.SetParent( transform, false );
			RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
			arrowRt.anchorMin = new Vector2( 0f, 0.5f );
			arrowRt.anchorMax = new Vector2( 0f, 0.5f );
			arrowRt.pivot = new Vector2( 0.5f, 0.5f );
			arrowRt.sizeDelta = new Vector2( 12f, 12f );
			arrowRt.anchoredPosition = new Vector2( 12f, 0f );
			chevron = arrowGo.GetComponent<Image>();
			chevron.sprite = ChevronSprite();
			chevron.color = textColor;
			chevron.raycastTarget = false;
			chevron.preserveAspect = true;

			GameObject labelGo = new GameObject( "Label", typeof( RectTransform ), typeof( TextMeshProUGUI ) );
			labelGo.transform.SetParent( transform, false );
			RectTransform labelRt = labelGo.GetComponent<RectTransform>();
			labelRt.anchorMin = Vector2.zero;
			labelRt.anchorMax = Vector2.one;
			labelRt.offsetMin = new Vector2( 22f, 0f );
			labelRt.offsetMax = new Vector2( -4f, 0f );
			label = labelGo.GetComponent<TextMeshProUGUI>();
			label.text = title;
			label.fontSize = 13f;
			label.fontStyle = FontStyles.Bold;
			label.alignment = TextAlignmentOptions.MidlineLeft;
			label.color = textColor;
			label.raycastTarget = false;
			label.enableWordWrapping = false;
			label.overflowMode = TextOverflowModes.Ellipsis;
			if( font != null )
				label.font = font;

			ApplyChevron();
		}

		public void SetExpanded( bool expanded )
		{
			Expanded = expanded;
			ApplyChevron();
		}

		public void OnPointerClick( PointerEventData eventData )
		{
			if( !Collapsible )
				return;
			if( eventData.button != PointerEventData.InputButton.Left )
				return;
			Expanded = !Expanded;
			ApplyChevron();
			if( OnToggled != null )
				OnToggled();
		}

		private void ApplyChevron()
		{
			if( chevron == null )
				return;
			chevron.enabled = Collapsible;
			chevron.rectTransform.localEulerAngles = Expanded ? new Vector3( 0f, 0f, -90f ) : Vector3.zero;
			if( label != null )
				label.rectTransform.offsetMin = new Vector2( Collapsible ? 22f : 8f, label.rectTransform.offsetMin.y );
		}

		private static Sprite chevronSprite;

		private static Sprite ChevronSprite()
		{
			if( chevronSprite != null )
				return chevronSprite;
			const int size = 32;
			var tex = new Texture2D( size, size, TextureFormat.RGBA32, false );
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.filterMode = FilterMode.Bilinear;
			var clear = new Color( 1f, 1f, 1f, 0f );
			for( int y = 0; y < size; y++ )
			{
				for( int x = 0; x < size; x++ )
					tex.SetPixel( x, y, clear );
			}
			// Right-pointing chevron. Rotation turns it downward when the section is open.
			for( int i = 0; i < 10; i++ )
			{
				Plot( tex, 10 + i, 6 + i );
				Plot( tex, 10 + i, 24 - i );
			}
			tex.Apply( false, false );
			chevronSprite = Sprite.Create( tex, new Rect( 0, 0, size, size ), new Vector2( 0.5f, 0.5f ), 100f );
			return chevronSprite;
		}

		private static void Plot( Texture2D tex, int x, int y )
		{
			for( int oy = -1; oy <= 1; oy++ )
			{
				for( int ox = -1; ox <= 1; ox++ )
				{
					int px = x + ox;
					int py = y + oy;
					if( px < 0 || py < 0 || px >= tex.width || py >= tex.height )
						continue;
					tex.SetPixel( px, py, Color.white );
				}
			}
		}
	}
}
