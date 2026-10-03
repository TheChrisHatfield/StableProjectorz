using System.IO;
using NUnit.Framework;

public sealed class HuntLoop144ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DeleteLast_GuardsMissingArchiveBeforeLatestGuid() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		int i = src.IndexOf("void OnDeleteLast_Button()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(420, src.Length - i));
		Assert.That(body, Does.Contain("var archive = GenData2D_Archive.instance"));
		Assert.That(body, Does.Contain("if (archive == null) return"));
	}
}
