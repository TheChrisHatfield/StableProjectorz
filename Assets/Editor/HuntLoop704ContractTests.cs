using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing txt input so the rest of setup still runs.</summary>
public sealed class HuntLoop704ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt704_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generation3D_Prompt_UI.cs");
		Assert.That(src, Does.Contain(@"if (_txt_input != null)"));
		Assert.That(src, Does.Contain(@"_txt_input.onValueChanged.AddListener((txt) => OnTextChanged(txt));"));
	}
}
