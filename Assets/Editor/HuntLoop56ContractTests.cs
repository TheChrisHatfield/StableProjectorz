using System.IO;
using NUnit.Framework;

/// <summary>
/// A duplicate SP_Version used to DestroyImmediate the live singleton and return without adopting itself.
/// </summary>
public sealed class HuntLoop56ContractTests {

	[Test]
	public void SpVersion_DuplicateAwake_KeepsExistingInstance() {
		string src = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "System", "SP Version", "SP_Version.cs"));
		int awake = src.IndexOf("void Awake()");
		int after = src.IndexOf("OnAfterAssemblyReload", awake);
		Assert.That(awake, Is.GreaterThan(0));
		Assert.That(after, Is.GreaterThan(awake));
		string body = src.Substring(awake, after - awake);
		Assert.That(body, Does.Not.Contain("DestroyImmediate(instance)"));
		Assert.That(body, Does.Contain("DestroyImmediate(this)"));
		Assert.That(body, Does.Contain("instance = this"));
		Assert.That(src, Does.Contain("if (ReferenceEquals(instance, this))"));
	}
}
