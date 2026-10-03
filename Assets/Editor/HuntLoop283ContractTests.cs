using System.IO;
using NUnit.Framework;

public sealed class HuntLoop283ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt283_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain(@"			SceneManager.sceneLoaded -= OnSceneLoadedMaybeOpenPending;

			if (_hidViewportStatusForModal && Viewport_StatusText.instance != null) {
				Viewport_StatusText.instance?.PreferVIsible(this);
				_hidViewportStatusForModal = false;
			}
			"));
	}
}
