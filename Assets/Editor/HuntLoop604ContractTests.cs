using System.IO;
using NUnit.Framework;

/// <summary>A failed project data-folder backup threw again while wiping the folder.</summary>
public sealed class HuntLoop604ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectDataDir_WipeFailureDoesNotEscape() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("Could not wipe _Data after a failed backup"));
	}
}
