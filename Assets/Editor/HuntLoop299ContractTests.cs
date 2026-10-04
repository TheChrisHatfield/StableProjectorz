using System.IO;
using NUnit.Framework;

public sealed class HuntLoop299ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop299_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Single_ImageInput_UI.cs");
		Assert.That(src, Does.Contain("Screenshot_MGR.instance?.PrefferAvoidSnippets(originalRequestor:this);"));
	}
}
