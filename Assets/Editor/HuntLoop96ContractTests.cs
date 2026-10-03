using System.IO;
using NUnit.Framework;

/// <summary>
/// Cursor normalization divided by a zero window, and viewport cursor position assumed the viewport existed.
/// </summary>
public sealed class HuntLoop96ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CursorMath_SkipsZeroWindowAndMissingViewport() {
		string src = Read("Assets", "_gm", "_Core", "IO", "Keyboard Mouse Input", "KeyMousePenInput.cs");
		Assert.That(src, Does.Contain("if (viewport == null) return Vector2.zero;"));
		Assert.That(src, Does.Contain("Mathf.Max(1, Screen.width)"));
		Assert.That(src, Does.Contain("static float InvScreenDiagonalOrOne()"));
	}
}
