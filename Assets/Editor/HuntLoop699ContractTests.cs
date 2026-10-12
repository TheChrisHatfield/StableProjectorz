using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing selectMode toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop699ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt699_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Clicking", "ClickSelectMeshes_Toggle_UI.cs");
		Assert.That(src, Does.Contain(@"if (_selectMode_toggle != null)"));
		Assert.That(src, Does.Contain(@"_selectMode_toggle.onValueChanged.AddListener(OnToggled);"));
	}
}
