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
		// Explorer caption glyphs sit in a ~10px box inside a 46px button.
		const float GlyphSize = 20f;
		const int TexSize = 32;
		const int GlyphPad = 8;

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
				ApplyGlyphMetrics();
				return;
			}

			maximizeGlyph = CreateButton( "CaptionMaximize", -ButtonWidth, MaximizeSprite(), ToggleMaximize ).transform.Find( "Glyph" ).GetComponent<Image>();
			CreateButton( "CaptionMinimize", -ButtonWidth * 2f, MinimizeSprite(), ToggleMinimize );
			CreateButton( "CaptionClose", 0f, CloseSprite(), Close );
			ApplyGlyphMetrics();
		}

		void ApplyGlyphMetrics()
		{
			ApplyOneGlyphMetrics( "CaptionMinimize" );
			ApplyOneGlyphMetrics( "CaptionMaximize" );
			ApplyOneGlyphMetrics( "CaptionClose" );
		}

		void ApplyOneGlyphMetrics( string name )
		{
			Transform t = titleBar != null ? titleBar.Find( name + "/Glyph" ) : null;
			if( t == null )
				return;
			RectTransform rt = t as RectTransform;
			if( rt != null )
				rt.sizeDelta = new Vector2( GlyphSize, GlyphSize );
			Image glyph = t.GetComponent<Image>();
			if( glyph != null )
			{
				glyph.preserveAspect = true;
				glyph.type = Image.Type.Simple;
				if( name == "CaptionMinimize" )
					glyph.sprite = MinimizeSprite();
				else if( name == "CaptionMaximize" )
					glyph.sprite = maximized ? RestoreSprite() : MaximizeSprite();
				else if( name == "CaptionClose" )
					glyph.sprite = CloseSprite();
			}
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

		Button CreateButton( string name, float right, Sprite glyph, UnityEngine.Events.UnityAction onClick )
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
			glyphRt.sizeDelta = new Vector2( GlyphSize, GlyphSize );
			Image glyphImage = glyphGo.GetComponent<Image>();
			glyphImage.sprite = glyph;
			glyphImage.color = Color.white;
			glyphImage.raycastTarget = false;
			glyphImage.preserveAspect = true;
			glyphImage.type = Image.Type.Simple;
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
				minimizeSprite = LineSprite( ( tex, s ) =>
				{
					int y = s / 2;
					StrokeLine( tex, GlyphPad, y, s - GlyphPad - 1, y );
				} );
			return minimizeSprite;
		}

		static Sprite MaximizeSprite()
		{
			if( maximizeSprite == null )
				maximizeSprite = LineSprite( ( tex, s ) => StrokeRect( tex, GlyphPad, GlyphPad, s - GlyphPad - 1, s - GlyphPad - 1 ) );
			return maximizeSprite;
		}

		static Sprite RestoreSprite()
		{
			if( restoreSprite == null )
				restoreSprite = LineSprite( ( tex, s ) =>
				{
					int inset = 4;
					StrokeRect( tex, GlyphPad + inset, GlyphPad, s - GlyphPad - 1, s - GlyphPad - 1 - inset );
					StrokeRect( tex, GlyphPad, GlyphPad + inset, s - GlyphPad - 1 - inset, s - GlyphPad - 1 );
				} );
			return restoreSprite;
		}

		static Sprite CloseSprite()
		{
			if( closeSprite == null )
				closeSprite = LineSprite( ( tex, s ) =>
				{
					int x0 = GlyphPad;
					int y0 = GlyphPad;
					int x1 = s - GlyphPad - 1;
					int y1 = s - GlyphPad - 1;
					StrokeLine( tex, x0, y0, x1, y1 );
					StrokeLine( tex, x0, y1, x1, y0 );
				} );
			return closeSprite;
		}

		static Sprite LineSprite( System.Action<Texture2D, int> draw )
		{
			Texture2D tex = new Texture2D( TexSize, TexSize, TextureFormat.RGBA32, false );
			tex.hideFlags = HideFlags.HideAndDontSave;
			tex.wrapMode = TextureWrapMode.Clamp;
			tex.filterMode = FilterMode.Bilinear;
			Color clear = new Color( 1f, 1f, 1f, 0f );
			for( int y = 0; y < TexSize; y++ )
				for( int x = 0; x < TexSize; x++ )
					tex.SetPixel( x, y, clear );
			draw( tex, TexSize );
			tex.Apply( false, false );
			Sprite sprite = Sprite.Create( tex, new Rect( 0, 0, TexSize, TexSize ), new Vector2( 0.5f, 0.5f ), 100f, 0, SpriteMeshType.FullRect );
			sprite.hideFlags = HideFlags.HideAndDontSave;
			return sprite;
		}

		static void StrokeRect( Texture2D tex, int x0, int y0, int x1, int y1 )
		{
			StrokeLine( tex, x0, y0, x1, y0 );
			StrokeLine( tex, x0, y1, x1, y1 );
			StrokeLine( tex, x0, y0, x0, y1 );
			StrokeLine( tex, x1, y0, x1, y1 );
		}

		// 2px stroke, thickened on the minor axis so a 45° X is not a 3px diamond.
		static void StrokeLine( Texture2D tex, int x0, int y0, int x1, int y1 )
		{
			int dx = Mathf.Abs( x1 - x0 );
			int dy = Mathf.Abs( y1 - y0 );
			int sx = x0 < x1 ? 1 : -1;
			int sy = y0 < y1 ? 1 : -1;
			int err = dx - dy;
			bool thickenAlongY = dx >= dy;
			while( true )
			{
				Plot( tex, x0, y0 );
				if( thickenAlongY )
					Plot( tex, x0, y0 - 1 );
				else
					Plot( tex, x0 - 1, y0 );
				if( x0 == x1 && y0 == y1 )
					break;
				int e2 = 2 * err;
				if( e2 > -dy )
				{
					err -= dy;
					x0 += sx;
				}
				if( e2 < dx )
				{
					err += dx;
					y0 += sy;
				}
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
