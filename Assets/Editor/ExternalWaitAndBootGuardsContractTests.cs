using System.IO;
using NUnit.Framework;

public sealed class WaitForRenderAllAlwaysCompletesContractTests {
	[Test]
	public void WaitForRenderAll_InvokesOnReadyInFinally() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("IEnumerator WaitForRenderAll_crtn(", System.StringComparison.Ordinal);
		int j = src.IndexOf("void Save_ViewTextures(", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("finally"));
		Assert.That(body, Does.Contain("onReady?.Invoke()"));
		Assert.That(body, Does.Contain("Objects_Renderer_MGR.instance != null"));
		int fin = body.IndexOf("finally", System.StringComparison.Ordinal);
		int clear = body.IndexOf("_skip_AO_blit = false", System.StringComparison.Ordinal);
		Assert.That(clear, Is.GreaterThan(fin), "AO skip must clear even when the wait is stopped");
		Assert.That(body.IndexOf("Force_KeepRenderingCameras(false)", System.StringComparison.Ordinal), Is.GreaterThan(fin));
	}
}

public sealed class UvStartColorNullGuardsContractTests {
	[Test]
	public void ApplyStartingColor_SkipsMissingProjectorAndViewCamera() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void ApplyStartingColor()", System.StringComparison.Ordinal);
		int end = src.IndexOf("void ToggleVertexColors(", i, System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(i));
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("ProjectorCameras_MGR.instance != null"));
		Assert.That(body, Does.Contain("if (view == null) return;"));
		int toggle = src.IndexOf("void ToggleVertexColors(", System.StringComparison.Ordinal);
		string toggleBody = src.Substring(toggle, System.Math.Min(400, src.Length - toggle));
		Assert.That(toggleBody, Does.Contain("ModelsHandler_3D_UI.instance != null"));
	}

	[Test]
	public void AntiSeams_DisposesChunkCopyIfDilationThrows() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void AntiSeams_maybe()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(900, src.Length - i));
		int dilate = body.IndexOf("Dillate(dilationArg)", System.StringComparison.Ordinal);
		int fin = body.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(dilate, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(dilate));
		Assert.That(body, Does.Contain("chunksCpy.Dispose()"));
	}
}

public sealed class SdVaeCoroutinesMgrGuardContractTests {
	[Test]
	public void Start_DefersUntilCoroutinesMgrReady() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("EnsureFetchLoopStarted_crtn"));
		Assert.That(src, Does.Contain("while (Coroutines_MGR.instance == null)"));
	}
}

public sealed class ExternalProcessWaitTimeoutContractTests {
	[Test]
	public void ShadowR_And_Rembg_PollHaveTimeoutAndProcessExit() {
		string shadow = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "TextureTools", "Delight", "ShadowR_PythonRunner.cs");
		string rembg = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BackgroundRemoval", "Rembg_PythonRunner.cs");
		foreach (string path in new[] { shadow, rembg }) {
			string src = File.ReadAllText(path);
			Assert.That(src, Does.Contain("maxWaitSec"), path);
			Assert.That(src, Does.Contain("IsProcessRunning(processId)"), path);
			Assert.That(src, Does.Contain("reportOk?.Invoke(false)"), path);
		}
	}
}

public sealed class FastPathSkyboxClearHonestyContractTests {
	[Test]
	public void IsSkyboxGradientClear_FalseWhenUnknown() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("public bool IsSkyboxGradientClear()", System.StringComparison.Ordinal);
		int j = src.IndexOf("public Color? GetSkyboxTopColor()", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, j - i);
		Assert.That(body, Does.Contain("if (!_isInitialized) return false;"));
		Assert.That(body, Does.Contain("if (skybox == null) return false;"));
	}
}
