using System.IO;
using NUnit.Framework;

public sealed class HuntLoop344ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop344_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("Global_Skeleton_UI.instance?.ForceLayoutRefreshAfterPanelResize();"));
	}
}
