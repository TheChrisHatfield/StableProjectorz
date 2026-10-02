using System.IO;
using NUnit.Framework;

/// <summary>
/// Brush cursor thickness wrote the cursor material before it was assigned.
/// </summary>
public sealed class HuntLoop90ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CursorThickness_SkipsMissingMaterial() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "Cursor_UI.cs");
		Assert.That(src, Does.Contain("if (_brushCursor_mat == null) return"));
	}
}
