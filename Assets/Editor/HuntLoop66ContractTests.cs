using System.IO;
using NUnit.Framework;

/// <summary>
/// A Trellis image slot threw when the image view, import helper, or save path was missing.
/// </summary>
public sealed class HuntLoop66ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TrellisSlot_SkipsMissingImageImportAndSavePath() {
		string slot = Read("Assets", "_gm", "Features", "3D Generate", "Trellis_v1", "Trellis_ImageSlot.cs");
		Assert.That(slot, Does.Contain("_image != null && _image.visibleTexture_ref != null"));
		Assert.That(slot, Does.Contain("if (_image == null) return \"\""));
		Assert.That(slot, Does.Contain("if (Images_ImportHelper.instance == null) return"));
		Assert.That(slot, Does.Contain("if (images == null) return"));
		Assert.That(slot, Does.Contain("if (kvp.Key == null) continue"));
		Assert.That(slot, Does.Contain("paths == null || paths.Length == 0"));
	}
}
