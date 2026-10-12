using System.IO;
using NUnit.Framework;

/// <summary>Let multi-image 3D input wake when its hint label is missing.</summary>
public sealed class HuntLoop697ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt697_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		Assert.That(src, Does.Contain(@"if (_multiFiles_hint_text != null)"));
	}
}
