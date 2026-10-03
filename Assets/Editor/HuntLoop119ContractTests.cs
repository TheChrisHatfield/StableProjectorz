using System.IO;
using NUnit.Framework;

/// <summary>
/// Sphere progress treated a failed progress request as a body and deserialized it.
/// </summary>
public sealed class HuntLoop119ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SphereProgress_ReturnsOnErrorOrBadBody() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Error fetching progress: \"+request.error,  false,  5,  progressVisibility:false );"));
		int err = src.IndexOf("Error fetching progress:");
		int ret = src.IndexOf("return;", err);
		int parse = src.IndexOf("DeserializeObject<SD_Generate_ProgressResponse>", err);
		Assert.That(ret, Is.GreaterThan(err));
		Assert.That(ret, Is.LessThan(parse));
		Assert.That(src, Does.Contain("catch { return; }"));
	}
}
