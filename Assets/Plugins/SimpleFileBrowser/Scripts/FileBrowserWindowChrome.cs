using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SimpleFileBrowser
{
	/// <summary>Minimize, maximize, and close on the file browser title bar.</summary>
	public class FileBrowserWindowChrome : MonoBehaviour
	{
		const float ButtonWidth = 46f;
		const float MinimizedHeight = 36f;

		FileBrowser browser;
		RectTransform titleBar;
		RectTransform window;
		RectTransform canvas;
		TextMeshProUGUI title;
		Image maximizeGlyph;
		readonly List<GameObject> collapsedBody = new List<GameObject>();

		bool minimized;
		bool maximized;
		bool hasFrame;
		Vector2 savedSize;
		Vector2 savedPos;
		Image windowImage;
		bool windowImageWasEnabled;
		VerticalLayoutGroup windowLayout;
		RectOffset savedPadding;
		float savedSpacing;

		public bool IsMinimized { get { return minimized; } }

		public static FileBrowserWindowChrome Ensure( FileBrowser browser, RectTransform titleBar, RectTransform window, RectTransform canvas, TextMeshProUGUI title )
		{
			if( titleBar == null || window == null )
				return null;

			FileBrowserWindowChrome chrome = titleBar.GetComponent<FileBrowserWindowChrome>();
			if( chrome == null )
				chrome = titleBar.gameObject.AddComponent<FileBrowserWindowChrome>();
			chrome.browser = browser;
			chrome.titleBar = titleBar;
			chrome.window = window;
			chrome.canvas = canvas;
			chrome.title = title;
			chrome.BuildButtons();
			chrome.InsetTitle();
			chrome.ApplyBarColor();
			return chrome;
		}

		public void RestoreForShow()
		{
			if( !minimized && !maximized )
				return;
			ApplySavedFrame();
		}

		void BuildButtons()
		{
			if( titleBar.Find( "CaptionClose" ) != null )
			{
				if( maximizeGlyph == null )
				{
					Transform glyph = titleBar.Find( "CaptionMaximize/Glyph" );
					if( glyph != null )
						maximizeGlyph = glyph.GetComponent<Image>();
				}
				return;
			}

			maximizeGlyph = CreateButton( "CaptionMaximize", -ButtonWidth, MaximizeSprite(), false, ToggleMaximize ).transform.Find( "Glyph" ).GetComponent<Image>();
			CreateButton( "CaptionMinimize", -ButtonWidth * 2f, MinimizeSprite(), false, ToggleMinimize );
			CreateButton( "CaptionClose", 0f, CloseSprite(), true, Close );
		}

		void ApplyBarColor()
		{
			Image barImage = titleBar.GetComponent<Image>();
			Color bar = barImage != null ? barImage.color : Color.white;
			Color glyphColor = title != null ? title.color : Color.white;
			ApplyOneButton( "CaptionMinimize", bar, glyphColor, false );
			ApplyOneButton( "CaptionMaximize", bar, glyphColor, false );
			ApplyOneButton( "CaptionClose", bar, glyphColor, true );
		}

		void ApplyOneButton( string name, Color bar, Color glyphColor, bool close )
		{
			Transform t = titleBar.Find( name );
			if( t == null )
				return;
			Image face = t.GetComponent<Image>();
			if( face != null )
				face.color = Color.white;
			Button button = t.GetComponent<Button>();
			if( button != null )
			{
				ColorBlock colors = button.colors;
				colors.normalColor = bar;
				colors.selectedColor = bar;
				colors.highlightedColor = close ? CloseHover : bar;
				colors.pressedColor = close ? ClosePressed : bar;
				colors.colorMultiplier = 1f;
				button.colors = colors;
			}
			Image glyph = t.Find( "Glyph" ) != null ? t.Find( "Glyph" ).GetComponent<Image>() : null;
			if( glyph != null )
				glyph.color = glyphColor;
			FileBrowserCaptionButton caption = t.GetComponent<FileBrowserCaptionButton>();
			if( caption != null )
				caption.restingGlyph = glyphColor;
		}

		Button CreateButton( string name, float right, Sprite glyph, bool close, UnityEngine.Events.UnityAction onClick )
		{
			GameObject go = new GameObject( name, typeof( RectTransform ), typeof( CanvasRenderer ), typeof( Image ), typeof( Button ), typeof( FileBrowserCaptionButton ) );
			go.transform.SetParent( titleBar, false );
			RectTransform rt = go.GetComponent<RectTransform>();
			rt.anchorMin = new Vector2( 1f, 0f );
			rt.anchorMax = new Vector2( 1f, 1f );
			rt.pivot = new Vector2( 1f, 0.5f );
			rt.sizeDelta = new Vector2( ButtonWidth, 0f );
			rt.anchoredPosition = new Vector2( right, 0f );

			Image face = go.GetComponent<Image>();
			face.color = Color.white;
			face.raycastTarget = true;

			Button button = go.GetComponent<Button>();
			button.targetGraphic = face;
			button.navigation = new Navigation { mode = Navigation.Mode.None };
			ColorBlock colors = button.colors;
			colors.fadeDuration = 0.05f;
			button.colors = colors;
			button.onClick.AddListener( onClick );

			GameObject glyphGo = new GameObject( "Glyph", typeof( RectTransform ), typeof( CanvasRenderer ), typeof( Image ) );
			glyphGo.transform.SetParent( go.transform, false );
			RectTransform glyphRt = glyphGo.GetComponent<RectTransform>();
			glyphRt.anchorMin = glyphRt.anchorMax = new Vector2( 0.5f, 0.5f );
			glyphRt.sizeDelta = new Vector2( 14f, 14f );
			Image glyphImage = glyphGo.GetComponent<Image>();
			glyphImage.sprite = glyph;
			glyphImage.color = Color.white;
			glyphImage.raycastTarget = false;
			if( close )
				go.GetComponent<FileBrowserCaptionButton>().glyph = glyphImage;
			return button;
		}

		void InsetTitle()
		{
			if( title == null )
				return;
			RectTransform rt = title.rectTransform;
			rt.offsetMin = new Vector2( 8f, rt.offsetMin.y );
			rt.offsetMax = new Vector2( -( ButtonWidth * 3f + 4f ), rt.offsetMax.y );
		}

		void ToggleMinimize()
		{
			if( minimized )
			{
				ApplySavedFrame();
				return;
			}
			RememberNormalFrame();
			minimized = true;
			maximized = false;
			SetMaximizeGlyph( false );
			CollapseBody();
			window.sizeDelta = new Vector2( window.sizeDelta.x, TitleStripHeight() );
			if( browser != null )
				browser.WindowIsMinimized = true;
			NotifySize();
		}

		void ToggleMaximize()
		{
			if( maximized )
			{
				ApplySavedFrame();
				return;
			}
			if( !minimized )
				RememberNormalFrame();
			ExpandBody();
			minimized = false;
			maximized = true;
			if( browser != null )
				browser.WindowIsMinimized = false;
			SetMaximizeGlyph( true );
			Vector2 canvasSize = CanvasSize();
			window.sizeDelta = canvasSize;
			window.anchoredPosition = Vector2.zero;
			NotifySize();
			if( browser != null )
				browser.EnsureWindowIsWithinBounds();
		}

		void Close()
		{
			if( browser != null )
				browser.CloseFromCaption();
		}

		void RememberNormalFrame()
		{
			if( minimized || maximized || window == null )
				return;
			savedSize = window.sizeDelta;
			savedPos = window.anchoredPosition;
			hasFrame = true;
		}

		void ApplySavedFrame()
		{
			ExpandBody();
			minimized = false;
			maximized = false;
			if( browser != null )
				browser.WindowIsMinimized = false;
			SetMaximizeGlyph( false );
			if( hasFrame && window != null )
			{
				window.sizeDelta = savedSize;
				window.anchoredPosition = savedPos;
			}
			NotifySize();
		}

		void CollapseBody()
		{
			collapsedBody.Clear();
			if( window == null || titleBar == null )
				return;
			// titleBackground is the dark strip inside Titlebar, not a direct child of the window.
			// Hiding every other direct child was turning Titlebar off and leaving the light window panel.
			Transform keep = titleBar;
			while( keep.parent != null && keep.parent != window )
				keep = keep.parent;
			for( int i = 0; i < window.childCount; i++ )
			{
				Transform child = window.GetChild( i );
				if( child == keep || !child.gameObject.activeSelf )
					continue;
				collapsedBody.Add( child.gameObject );
				child.gameObject.SetActive( false );
			}

			windowImage = window.GetComponent<Image>();
			if( windowImage != null )
			{
				windowImageWasEnabled = windowImage.enabled;
				windowImage.enabled = false;
			}

			windowLayout = window.GetComponent<VerticalLayoutGroup>();
			if( windowLayout != null )
			{
				savedPadding = new RectOffset( windowLayout.padding.left, windowLayout.padding.right, windowLayout.padding.top, windowLayout.padding.bottom );
				savedSpacing = windowLayout.spacing;
				windowLayout.padding = new RectOffset( 0, 0, 0, 0 );
				windowLayout.spacing = 0f;
			}
		}

		float TitleStripHeight()
		{
			if( titleBar == null )
				return MinimizedHeight;
			Transform keep = titleBar;
			while( keep.parent != null && keep.parent != window )
				keep = keep.parent;
			LayoutElement layout = keep.GetComponent<LayoutElement>();
			if( layout != null && layout.preferredHeight > 1f )
				return layout.preferredHeight;
			return MinimizedHeight;
		}

		void ExpandBody()
		{
			for( int i = 0; i < collapsedBody.Count; i++ )
			{
				if( collapsedBody[i] != null )
					collapsedBody[i].SetActive( true );
			}
			collapsedBody.Clear();
			if( windowImage != null )
			{
				windowImage.enabled = windowImageWasEnabled;
				windowImage = null;
			}
			if( windowLayout != null )
			{
				windowLayout.padding = savedPadding;
				windowLayout.spacing = savedSpacing;
				windowLayout = null;
			}
		}

		void NotifySize()
		{
			if( browser != null && window != null )
				browser.OnWindowDimensionsChanged( window.sizeDelta );
		}

		void SetMaximizeGlyph( bool restore )
		{
			if( maximizeGlyph != null )
				maximizeGlyph.sprite = restore ? RestoreSprite() : MaximizeSprite();
		}

		Vector2 CanvasSize()
		{
			if( canvas == null )
				return new Vector2( 800f, 600f );
			Vector2 size = canvas.sizeDelta;
			if( size.x < 2f || size.y < 2f )
				size = canvas.rect.size;
			if( size.x < 2f )
				size.x = 800f;
			if( size.y < 2f )
				size.y = 600f;
			return size;
		}

		static readonly Color CloseHover = new Color( 0.86f, 0.22f, 0.18f, 1f );
		static readonly Color ClosePressed = new Color( 0.72f, 0.14f, 0.12f, 1f );
		static Sprite minimizeSprite;
		static Sprite maximizeSprite;
		static Sprite restoreSprite;
		static Sprite closeSprite;

		static Sprite MinimizeSprite()
		{
			if( minimizeSprite == null )
				minimizeSprite = LineSprite( ( tex, s ) => { for( int x = 7; x < s - 7; x++ ) Plot( tex, x, 8 ); } );
			return minimizeSprite;
		}

		static Sprite MaximizeSprite()
		{
			if( maximizeSprite == null )
				maximizeSprite = LineSprite( ( tex, s ) => StrokeRect( tex, 7, 7, s - 8, s - 8 ) );
			return maximizeSprite;
		}

		static Sprite RestoreSprite()
		{
			if( restoreSprite == null )
				restoreSprite = LineSprite( ( tex, s ) =>
				{
					StrokeRect( tex, 10, 6, s - 6, s - 12 );
					StrokeRect( tex, 6, 12, s - 12, s - 6 );
				} );
			return restoreSprite;
		}

		static Sprite CloseSprite()
		{
			if( closeSprite == null )
				closeSprite = LineSprite( ( tex, s ) =>
				{
					for( int i = 0; i < 12; i++ )
					{
						Plot( tex, 8 + i, 8 + i );
						Plot( tex, 19 - i, 8 + i );
					}
				} );
			return closeSprite;
		}

		static Sprite LineSprite( System.Action<Texture2D, int> draw )
		{
			const int size = 32;
			Texture2D tex = new Texture2D( size, size, TextureFormat.RGBA32, false );
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.filterMode = FilterMode.Bilinear;
			Color clear = new Color( 1f, 1f, 1f, 0f );
			for( int y = 0; y < size; y++ )
				for( int x = 0; x < size; x++ )
					tex.SetPixel( x, y, clear );
			draw( tex, size );
			tex.Apply( false, false );
			return Sprite.Create( tex, new Rect( 0, 0, size, size ), new Vector2( 0.5f, 0.5f ), 100f );
		}

		static void StrokeRect( Texture2D tex, int x0, int y0, int x1, int y1 )
		{
			for( int x = x0; x <= x1; x++ )
			{
				Plot( tex, x, y0 );
				Plot( tex, x, y1 );
			}
			for( int y = y0; y <= y1; y++ )
			{
				Plot( tex, x0, y );
				Plot( tex, x1, y );
			}
		}

		static void Plot( Texture2D tex, int x, int y )
		{
			if( x < 0 || y < 0 || x >= tex.width || y >= tex.height )
				return;
			tex.SetPixel( x, y, Color.white );
		}
	}

	/// <summary>Keeps a caption-button drag from moving the window.</summary>
	public class FileBrowserCaptionButton : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
	{
		public Image glyph;
		public Color restingGlyph = Color.white;

		public void OnBeginDrag( PointerEventData eventData ) { }
		public void OnDrag( PointerEventData eventData ) { }
		public void OnEndDrag( PointerEventData eventData ) { }

		public void OnPointerEnter( PointerEventData eventData )
		{
			if( glyph != null )
				glyph.color = Color.white;
		}

		public void OnPointerExit( PointerEventData eventData )
		{
			if( glyph != null )
				glyph.color = restingGlyph;
		}
	}
}
