using System.IO;
using NUnit.Framework;

public sealed class HuntLoop487ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop487_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("ConfirmPopup_UI.instance?.Show(confirmMsg, onYes: OnYes, OnNo);"));
	}
}
