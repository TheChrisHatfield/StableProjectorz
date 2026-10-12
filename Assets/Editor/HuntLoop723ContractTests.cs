using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing mirrorButton so the rest of setup still runs.</summary>
public sealed class HuntLoop723ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt723_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Trellis_v1", "Trellis_ImageSlot.cs");
		Assert.That(src, Does.Contain(@"if (_mirrorButton != null)"));
		Assert.That(src, Does.Contain(@"_mirrorButton.onClick.AddListener( OnMirrorButton );"));
	}
}
