using System.IO;
using NUnit.Framework;

/// <summary>
/// Project save indexed the file-dialog result and invoked the composite callback with no empty check.
/// </summary>
public sealed class HuntLoop65ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectSave_SkipsEmptyDialogAndNullCompositeCallback() {
		string helper = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(helper, Does.Contain("FileBrowser.Result == null"));
		Assert.That(helper, Does.Contain("FileBrowser.Result.Length == 0"));
		Assert.That(helper, Does.Contain("string.IsNullOrWhiteSpace(FileBrowser.Result[0])"));
		Assert.That(helper, Does.Contain("saveFinalTexs?.Invoke(spz.filepath_dataDir"));
		Assert.That(helper, Does.Contain("saveFinalTex?.Invoke()"));
		Assert.That(helper, Does.Not.Contain("saveFinalTexs( spz.filepath_dataDir"));
		Assert.That(helper, Does.Not.Contain("saveFinalTex();"));
	}
}
