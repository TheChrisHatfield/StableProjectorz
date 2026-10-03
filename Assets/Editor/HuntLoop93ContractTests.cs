using System.IO;
using NUnit.Framework;

/// <summary>
/// Viewport hover raycast threw when a hit had no GameObject.
/// </summary>
public sealed class HuntLoop93ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewportRaycast_SkipsHitWithoutGameObject() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI_EventListener.cs");
		Assert.That(src, Does.Contain("if (r.gameObject == null) continue;"));
	}
}
