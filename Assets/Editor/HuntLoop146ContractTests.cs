using System.IO;
using NUnit.Framework;

public sealed class HuntLoop146ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OnAfterAllLoaded_SkipsCameraRestoreWhenArchiveMissing() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		int i = src.IndexOf("void OnAfter_AllLoaded()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(380, src.Length - i));
		Assert.That(body, Does.Contain("var archive = GenData2D_Archive.instance"));
		Assert.That(body, Does.Contain("if (archive == null) return"));
	}
}
