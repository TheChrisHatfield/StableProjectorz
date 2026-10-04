using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// A 3D generate with no picture sent a blank image, and the ready check threw when a control was missing.
/// </summary>
public sealed class HuntLoop541ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OmitBlankBase64_DropsEmptyEncodings() {
		var kept = Gen3D_ImageInputs_UI.OmitBlankBase64(new[] { "", null, "abc", "" });
		Assert.That(kept.Count, Is.EqualTo(1));
		Assert.That(kept[0], Is.EqualTo("abc"));
		Assert.That(Gen3D_ImageInputs_UI.OmitBlankBase64(null).Count, Is.EqualTo(0));
	}

	[Test]
	public void ImageInputs_SkipMissingSlotAndUnboundControls() {
		string single = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Single_ImageInput_UI.cs");
		Assert.That(single, Does.Contain("_mySlot == null || !_mySlot.has_image()"));
		Assert.That(single, Does.Contain("slot.visibleTexture_ref == null"));

		string multi = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		Assert.That(multi, Does.Contain("s != null && s.has_image()"));
		Assert.That(multi, Does.Contain("OmitBlankBase64"));

		string elem = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_InputElement_UI.cs");
		Assert.That(elem, Does.Contain("_imageInputs != null && _imageInputs.numImages()"));
		Assert.That(elem, Does.Contain("_circle_slider != null ? _circle_slider.value : null"));
	}
}
