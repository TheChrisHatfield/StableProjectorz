using System.IO;
using NUnit.Framework;

public sealed class ControlNetCopyFromAnotherContractTests {

	[Test]
	public void ThresholdCopy_UsesTheOtherSlidersValue() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ThreshSliders.cs"));
		Assert.That(src, Does.Contain("_sliderA.SetSliderValue(other._sliderA.value, true)"));
		Assert.That(src, Does.Contain("_sliderB.SetSliderValue(other._sliderB.value, true)"));
		Assert.That(src, Does.Not.Contain("SetSliderValue(_sliderA.value, true)"));
		Assert.That(src, Does.Contain("if (other == null) return;"));
	}
}
