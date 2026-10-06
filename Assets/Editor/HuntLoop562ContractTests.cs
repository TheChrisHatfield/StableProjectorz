using System.IO;
using NUnit.Framework;

/// <summary>A decoded project image with no size still became a render texture.</summary>
public sealed class HuntLoop562ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectImage_RejectsZeroDecode() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "ProjectSaveLoad_Helper.cs");
		Assert.That(src, Does.Contain("if (tex2D_temp.width < 1 || tex2D_temp.height < 1)"));
	}
}
