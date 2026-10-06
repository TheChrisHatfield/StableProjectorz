using System.IO;
using NUnit.Framework;

/// <summary>HTTP resource routing used culture-sensitive lowercasing, so I in a path missed its case on Turkish locales.</summary>
public sealed class HuntLoop629ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HttpRoute_LowercasesInvariant() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs");
		Assert.That(src, Does.Contain("resource.ToLowerInvariant()"));
	}
}
