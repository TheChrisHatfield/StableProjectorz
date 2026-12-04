using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// x2 / extras failures from Forge arrive as JSON wrappers; the viewport must show the
/// human message (missing upscaler), not the raw AssertionError blob.
/// </summary>
public sealed class ForgeApiErrorTextTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ExtrasMissingUpscalerJson_IsReadableAdvice() {
		const string raw =
			"{\"error\":\"AssertionError\",\"detail\":\"\",\"body\":\"\",\"message\":\"could not find upscaler named R-ESRGAN 4x+\"}";
		string shown = ForgeApiErrorText.FormatForStatus(raw);
		Assert.That(shown, Does.Contain("Couldn't find upscaler"));
		Assert.That(shown, Does.Contain("R-ESRGAN 4x+"));
		Assert.That(shown, Does.Contain("Upscalers dropdown"));
		Assert.That(shown, Does.Not.Contain("AssertionError"));
		Assert.That(shown, Does.Not.Contain("\"error\""));
	}

	[Test]
	public void FromFields_PrefersMessageOverExceptionType() {
		string shown = ForgeApiErrorText.FromFields("AssertionError", "", "could not find upscaler named R-ESRGAN 4x+");
		Assert.That(shown, Does.Contain("Couldn't find upscaler"));
		Assert.That(shown, Does.Not.Contain("AssertionError"));
	}

	[Test]
	public void FastApiDetailArray_JoinsMsg() {
		const string raw = "{\"detail\":[{\"loc\":[\"body\"],\"msg\":\"field required\",\"type\":\"value_error.missing\"}]}";
		string shown = ForgeApiErrorText.FormatForStatus(raw);
		Assert.That(shown, Does.Contain("field required"));
		Assert.That(shown, Does.Not.Contain("\"loc\""));
	}

	[Test]
	public void OomJson_IsSingleSentenceNotRawDump() {
		const string raw = "{\"error\":\"RuntimeError\",\"message\":\"CUDA out of memory. Tried to allocate 2.00 GiB\"}";
		string shown = ForgeApiErrorText.FormatForStatus(raw);
		Assert.That(shown, Does.Contain("GPU out of memory"));
		Assert.That(shown, Does.Not.Contain("RuntimeError"));
		Assert.That(shown, Does.Not.Contain("Tried to allocate"));
	}

	[Test]
	public void Helper_UsesFormatterAndResolvesUpscalerBeforeExtras() {
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(helper, Does.Contain("ForgeApiErrorText.FormatForStatus"));
		Assert.That(helper, Does.Contain("TryResolveUpscalerForRequest"));
		int resolveAt = helper.IndexOf("TryResolveUpscalerForRequest", System.StringComparison.Ordinal);
		int startAt = helper.IndexOf("Start_GenerationRequest(Generate_RequestingWhat.upscale)", System.StringComparison.Ordinal);
		Assert.That(resolveAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(startAt, Is.GreaterThan(resolveAt));
		Assert.That(helper, Does.Contain("alreadyExplained"));
		string maker = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(maker, Does.Not.Contain("string.IsNullOrEmpty(upscaler_name) ? \"R-ESRGAN 4x+\""));
		Assert.That(maker, Does.Contain("if (payload_ == null)"));
		string upscalers = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(upscalers, Does.Contain("_preferedModelName_viaLoad"));
		Assert.That(upscalers, Does.Contain("Catalog not loaded"));
	}
}
