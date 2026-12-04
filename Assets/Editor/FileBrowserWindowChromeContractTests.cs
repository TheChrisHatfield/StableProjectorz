using System.IO;
using System.Reflection;
using NUnit.Framework;
using SimpleFileBrowser;
using UnityEngine;

/// <summary>The file browser title bar has minimize, maximize, and close.</summary>
public sealed class FileBrowserWindowChromeContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TitleBar_HasCaptionButtons() {
		string chrome = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowserWindowChrome.cs");
		Assert.That(chrome, Does.Contain("CaptionMinimize"));
		Assert.That(chrome, Does.Contain("CaptionMaximize"));
		Assert.That(chrome, Does.Contain("CaptionClose"));
		Assert.That(chrome, Does.Contain("colors.normalColor = bar"));
		Assert.That(chrome, Does.Contain("ApplyBarColor"));
		Assert.That(chrome, Does.Contain("keep.parent != window"));
		Assert.That(chrome, Does.Contain("windowImage.enabled = false"));
		Assert.That(chrome, Does.Contain("TitleStripHeight"));
		Assert.That(chrome, Does.Contain("CloseFromCaption"));
		Assert.That(chrome, Does.Contain("const float GlyphSize = 20f"));
		Assert.That(chrome, Does.Contain("const int GlyphPad = 8"));
		Assert.That(chrome, Does.Contain("StrokeLine"));
		Assert.That(chrome, Does.Contain("thickenAlongY"));
		Assert.That(chrome, Does.Contain("ApplyGlyphMetrics"));
		Assert.That(chrome, Does.Contain("preserveAspect = true"));
		Assert.That(chrome, Does.Contain("SpriteMeshType.FullRect"));

		string browser = Read("Assets", "Plugins", "SimpleFileBrowser", "Scripts", "FileBrowser.cs");
		Assert.That(browser, Does.Contain("EnsureWindowChrome"));
		Assert.That(browser, Does.Contain("WindowIsMinimized"));
	}

	[Test]
	public void CaptionGlyphs_ShareCenteredBox() {
		var min = Bounds(Bake("MinimizeSprite"));
		var max = Bounds(Bake("MaximizeSprite"));
		var close = Bounds(Bake("CloseSprite"));

		Assert.That(close.maxX - close.minX, Is.EqualTo(max.maxX - max.minX).Within(2));
		Assert.That(close.maxY - close.minY, Is.EqualTo(max.maxY - max.minY).Within(2));
		Assert.That(min.maxX - min.minX, Is.EqualTo(max.maxX - max.minX).Within(2));
		Assert.That((close.minX + close.maxX) * 0.5f, Is.EqualTo(15.5f).Within(1.5f));
		Assert.That((close.minY + close.maxY) * 0.5f, Is.EqualTo(15.5f).Within(1.5f));
		Assert.That((max.minX + max.maxX) * 0.5f, Is.EqualTo(15.5f).Within(1.5f));
		Assert.That((max.minY + max.maxY) * 0.5f, Is.EqualTo(15.5f).Within(1.5f));
		Assert.That((min.minY + min.maxY) * 0.5f, Is.EqualTo(15.5f).Within(1.5f));
	}

	static Texture2D Bake(string method) {
		var mi = typeof(FileBrowserWindowChrome).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
		Assert.That(mi, Is.Not.Null, method);
		var sprite = (Sprite)mi.Invoke(null, null);
		Assert.That(sprite, Is.Not.Null);
		Assert.That(sprite.texture, Is.Not.Null);
		return sprite.texture;
	}

	static (int minX, int minY, int maxX, int maxY) Bounds(Texture2D tex) {
		int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
		for (int y = 0; y < tex.height; y++) {
			for (int x = 0; x < tex.width; x++) {
				if (tex.GetPixel(x, y).a < 0.5f) continue;
				if (x < minX) minX = x;
				if (y < minY) minY = y;
				if (x > maxX) maxX = x;
				if (y > maxY) maxY = y;
			}
		}
		Assert.That(maxX, Is.GreaterThanOrEqualTo(0), "glyph must have opaque pixels");
		return (minX, minY, maxX, maxY);
	}
}
