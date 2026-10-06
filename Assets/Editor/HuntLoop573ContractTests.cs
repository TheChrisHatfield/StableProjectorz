using System.IO;
using NUnit.Framework;

/// <summary>A data-folder image that decoded empty still became a render texture.</summary>
public sealed class HuntLoop573ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DataFolderRt_RejectsEmptyDecode() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("if (tempTex2D.width < 1 || tempTex2D.height < 1)"));
	}
}
