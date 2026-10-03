using System.IO;
using NUnit.Framework;

public sealed class HuntLoop151ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OnAfterAllLoaded_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		int i = src.IndexOf("public void OnAfter_AllLoaded()", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(320, src.Length - i));
		Assert.That(body, Does.Contain("if (archive == null) return"));
	}
}
