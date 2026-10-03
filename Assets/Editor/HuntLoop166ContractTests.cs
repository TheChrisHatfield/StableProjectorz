using System.IO;
using NUnit.Framework;

public sealed class HuntLoop166ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CloneGenData_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		int i = src.IndexOf("make_clonedGenData2D", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(520, src.Length - i));
		Assert.That(body, Does.Contain("if (archive == null)"));
	}
}
