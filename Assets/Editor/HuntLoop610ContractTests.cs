using System.IO;
using NUnit.Framework;

/// <summary>The axis gizmo icon loader only caught IOException, so a locked file threw through the UI.</summary>
public sealed class HuntLoop610ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CenterIconLoad_CatchesAnyReadFailure() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "ViewportAxisGizmo_UI.cs");
		Assert.That(src, Does.Contain("catch (Exception e)"));
		Assert.That(src, Does.Contain("Could not read center icon"));
		Assert.That(src, Does.Not.Contain("catch (IOException"));
	}
}
