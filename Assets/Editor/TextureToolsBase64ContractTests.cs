using System;
using NUnit.Framework;
using UnityEngine;

/// <summary>Failed Forge payloads must not throw or leak 2x2 stubs into Art icons.</summary>
public sealed class TextureToolsBase64ContractTests {

	[Test]
	public void EmptyAndGarbage_ReturnNull_NoThrow() {
		Assert.That(spz.TextureTools_SPZ.Base64ToTexture(null), Is.Null);
		Assert.That(spz.TextureTools_SPZ.Base64ToTexture(""), Is.Null);
		Assert.That(spz.TextureTools_SPZ.Base64ToTexture("not-base64!!!"), Is.Null);
		Assert.That(spz.TextureTools_SPZ.Base64ToTexture("data:image/png;base64,"), Is.Null);
	}

	[Test]
	public void ValidPng_Loads() {
		var src = new Texture2D(8, 8, TextureFormat.RGBA32, false);
		try {
			for (int y = 0; y < 8; y++)
				for (int x = 0; x < 8; x++)
					src.SetPixel(x, y, new Color(x / 7f, y / 7f, 0.2f, 1f));
			src.Apply();
			string b64 = spz.TextureTools_SPZ.TextureToBase64(src);
			var got = spz.TextureTools_SPZ.Base64ToTexture(b64);
			try {
				Assert.That(got, Is.Not.Null);
				Assert.That(got.width, Is.EqualTo(8));
				Assert.That(got.height, Is.EqualTo(8));
			} finally {
				if (got != null) UnityEngine.Object.DestroyImmediate(got);
			}
		} finally {
			UnityEngine.Object.DestroyImmediate(src);
		}
	}

	[Test]
	public void DataUriPng_StripsHeader() {
		var src = new Texture2D(4, 4, TextureFormat.RGBA32, false);
		try {
			src.SetPixels(new Color[] {
				Color.red, Color.green, Color.blue, Color.white,
				Color.red, Color.green, Color.blue, Color.white,
				Color.red, Color.green, Color.blue, Color.white,
				Color.red, Color.green, Color.blue, Color.white,
			});
			src.Apply();
			string raw = spz.TextureTools_SPZ.TextureToBase64(src);
			var got = spz.TextureTools_SPZ.Base64ToTexture("data:image/png;base64," + raw);
			try {
				Assert.That(got, Is.Not.Null);
				Assert.That(got.width, Is.EqualTo(4));
			} finally {
				if (got != null) UnityEngine.Object.DestroyImmediate(got);
			}
		} finally {
			UnityEngine.Object.DestroyImmediate(src);
		}
	}
}
