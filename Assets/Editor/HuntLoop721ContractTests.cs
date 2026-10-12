using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing discord button so the rest of setup still runs.</summary>
public sealed class HuntLoop721ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt721_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs");
		Assert.That(src, Does.Contain(@"if (_discord_button != null)"));
		Assert.That(src, Does.Contain(@"_discord_button.onClick.AddListener( OnJoinDiscordButton );"));
	}
}
