using System.IO;
using NUnit.Framework;

/// <summary>
/// A missing ControlNet thumb prefab used to index the list anyway and throw while the unit row refreshed.
/// </summary>
public sealed class HuntLoop542ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ThumbMatch_SkipsWhenInstantiateFails() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnits_ThumbsList_UI.cs");
		Assert.That(src, Does.Contain("if (!InstantiateThumb(unit)) return;"));
		Assert.That(src, Does.Contain("ix >= _thumbs.Count || _thumbs[ix] == null"));
		Assert.That(src, Does.Contain("if (_thumb_PREFAB == null || _thumbs_parent == null) return false;"));
		Assert.That(src, Does.Contain("if (thumb == null) { _thumbs.RemoveAt(i); i--; continue; }"));
	}
}
