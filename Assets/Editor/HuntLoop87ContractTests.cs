using System.IO;
using NUnit.Framework;

/// <summary>
/// Art-icon hover raycast threw when the event system or keyboard device was not ready.
/// </summary>
public sealed class HuntLoop87ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconHover_SkipsMissingEventSystemAndKeyboard() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("if (EventSystem.current == null) return null"));
		Assert.That(src, Does.Contain("KeyMousePenInput.isKey_alt_pressed()"));
		Assert.That(src, Does.Not.Contain("Keyboard.current.altKey"));
		Assert.That(src, Does.Contain("result.gameObject == null"));
	}
}
