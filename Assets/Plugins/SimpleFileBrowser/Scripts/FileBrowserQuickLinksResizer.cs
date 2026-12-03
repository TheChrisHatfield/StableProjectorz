using UnityEngine;
using UnityEngine.EventSystems;

namespace SimpleFileBrowser
{
	/// <summary>
	/// Drag handle on the quick-links divider so the left pane can grow wide enough for full folder names.
	/// </summary>
	public class FileBrowserQuickLinksResizer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IScrollHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
	{
		private FileBrowser browser;
		private bool hovering;
		private bool resizing;
		private static Texture2D horizontalResizeCursor;

		public void Init( FileBrowser browser )
		{
			this.browser = browser;
		}

		public void OnPointerEnter( PointerEventData eventData )
		{
			hovering = true;
			if( !resizing )
				ShowResizeCursor();
		}

		public void OnPointerExit( PointerEventData eventData )
		{
			hovering = false;
			if( !resizing )
				ShowDefaultCursor();
		}

		public void OnPointerDown( PointerEventData eventData )
		{
			resizing = true;
			ShowResizeCursor();
			if( browser != null )
				browser.SetQuickLinksWidthFromPointer( eventData );
		}

		public void OnScroll( PointerEventData eventData )
		{
			if( browser != null )
				browser.ScrollBesideDivider( eventData );
		}

		public void OnPointerUp( PointerEventData eventData )
		{
			if( eventData.dragging )
				return;

			resizing = false;
			if( browser != null )
				browser.PersistQuickLinksWidth();
			if( hovering )
				ShowResizeCursor();
			else
				ShowDefaultCursor();
		}

		public void OnInitializePotentialDrag( PointerEventData eventData )
		{
			// Start the resize on the first pixel of movement instead of the EventSystem drag threshold.
			eventData.useDragThreshold = false;
		}

		public void OnBeginDrag( PointerEventData eventData )
		{
			resizing = true;
			ShowResizeCursor();
			if( browser != null )
				browser.SetQuickLinksWidthFromPointer( eventData );
		}

		public void OnDrag( PointerEventData eventData )
		{
			ShowResizeCursor();
			if( browser != null )
				browser.SetQuickLinksWidthFromPointer( eventData );
		}

		public void OnEndDrag( PointerEventData eventData )
		{
			resizing = false;
			if( browser != null )
				browser.PersistQuickLinksWidth();
			if( hovering )
				ShowResizeCursor();
			else
				ShowDefaultCursor();
		}

		private void OnDisable()
		{
			hovering = false;
			resizing = false;
			ShowDefaultCursor();
		}

		private void ShowDefaultCursor()
		{
			Cursor.SetCursor( null, Vector2.zero, CursorMode.Auto );
		}

		private void ShowResizeCursor()
		{
			Texture2D cursor = HorizontalResizeCursor();
			if( cursor == null )
				return;
			Cursor.SetCursor( cursor, new Vector2( cursor.width * 0.5f, cursor.height * 0.5f ), CursorMode.Auto );
		}

		private static Texture2D HorizontalResizeCursor()
		{
			if( horizontalResizeCursor != null )
				return horizontalResizeCursor;

			const int size = 32;
			var tex = new Texture2D( size, size, TextureFormat.RGBA32, false );
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.filterMode = FilterMode.Point;
			var clear = new Color( 0f, 0f, 0f, 0f );
			var ink = new Color( 0.12f, 0.10f, 0.08f, 1f );
			var paper = Color.white;
			for( int y = 0; y < size; y++ )
			{
				for( int x = 0; x < size; x++ )
					tex.SetPixel( x, y, clear );
			}

			int mid = size / 2;
			for( int x = 6; x <= size - 7; x++ )
			{
				Stamp( tex, x, mid, ink, paper );
				Stamp( tex, x, mid - 1, ink, paper );
			}
			for( int i = 0; i < 6; i++ )
			{
				Stamp( tex, 6 + i, mid - i, ink, paper );
				Stamp( tex, 6 + i, mid + i, ink, paper );
				Stamp( tex, size - 7 - i, mid - i, ink, paper );
				Stamp( tex, size - 7 - i, mid + i, ink, paper );
			}

			tex.Apply( false, false );
			horizontalResizeCursor = tex;
			return horizontalResizeCursor;
		}

		private static void Stamp( Texture2D tex, int x, int y, Color ink, Color paper )
		{
			if( x < 1 || y < 1 || x >= tex.width - 1 || y >= tex.height - 1 )
				return;
			tex.SetPixel( x, y, paper );
			for( int oy = -1; oy <= 1; oy++ )
			{
				for( int ox = -1; ox <= 1; ox++ )
				{
					if( ox == 0 && oy == 0 )
						continue;
					Color existing = tex.GetPixel( x + ox, y + oy );
					if( existing.a < 0.5f )
						tex.SetPixel( x + ox, y + oy, ink );
				}
			}
		}
	}
}
