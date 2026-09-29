using System.IO;
using NUnit.Framework;

/// <summary>
/// txt2img (FLUX Gen Art) must capture SD depth after LateUpdate, matching CN preview + icon byproducts.
/// </summary>
public sealed class SdTxt2imgDepthCaptureContractTests {

	[Test]
	public void Txt2imgPrep_WaitsEndOfFrameBeforePayload() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("IEnumerator Generate_txt2Img_crtn(", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int end = src.IndexOf("IEnumerator Generate_img2img_crtn(", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("Create_txt2img_payload"));
		Assert.That(body, Does.Contain("WaitForEndOfFrame"));
		Assert.That(body, Does.Contain("content_depthRender"));
	}

	[Test]
	public void ControlNetDepthSend_RefreshesSdDepthBeforeSnapshot() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("GetDisposable_DepthTexture"));
		Assert.That(src, Does.Contain("content_depthRender"));
	}
}
