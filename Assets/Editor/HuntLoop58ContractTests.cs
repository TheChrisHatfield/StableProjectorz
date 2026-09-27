using System.IO;
using NUnit.Framework;

/// <summary>
/// Ctrl+Shift+G used to start art and then replace it with a background job.
/// Generate also threw when the workflow ribbon, skybox, or a destroyed Control Net slot was missing.
/// </summary>
public sealed class HuntLoop58ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GenerateShortcuts_DoNotFireArtAndBackgroundTogether() {
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		int update = hub.IndexOf("void Update()");
		int awake = hub.IndexOf("void Awake()", update);
		Assert.That(update, Is.GreaterThan(0));
		Assert.That(awake, Is.GreaterThan(update));
		string body = hub.Substring(update, awake - update);
		Assert.That(body, Does.Contain("if (ctrl && !shift)"));
		Assert.That(body, Does.Contain("else if (shift && !ctrl)"));
		Assert.That(body, Does.Not.Contain("GetKeyDown(KeyCode.G) && KeyMousePenInput"));
		Assert.That(body, Does.Not.Contain("GetKeyDown(KeyCode.V) && KeyMousePenInput"));
	}

	[Test]
	public void GeneratePath_MissingRibbonOrSlot_DoesNotThrow() {
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(hub, Does.Contain("workflow != null && workflow.isMode_using_img2img()"));
		Assert.That(hub, Does.Contain("sky != null && sky.isGradientColorClear==false"));
		Assert.That(hub, Does.Contain("texRef == null || texRef.tex2D==null"));
		Assert.That(hub, Does.Contain("if (ReferenceEquals(instance, this))"));

		string unit = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(unit, Does.Contain("workflowOptions != null && workflowOptions.ignoreDepthOrNormals"));

		string list = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		int destroy = list.IndexOf("bool destroyExcess(");
		Assert.That(destroy, Is.GreaterThan(0));
		string destroyBody = list.Substring(destroy, 500);
		Assert.That(destroyBody, Does.Contain("if (unit == null) continue"));
	}
}
