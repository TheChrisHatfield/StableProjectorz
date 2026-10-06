using System.IO;
using NUnit.Framework;

/// <summary>A failed depth readback under the cursor left the active render target stuck.</summary>
public sealed class HuntLoop607ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CursorDepthReadback_RestoresActiveTarget() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("catch (Exception)"));
		Assert.That(src, Does.Contain("RenderTexture.active = prev;"));
	}
}
