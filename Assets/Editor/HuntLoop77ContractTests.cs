using System.IO;
using NUnit.Framework;

/// <summary>
/// The SD input column stretched every frame against a missing parent, and resolution chips threw when unassigned.
/// </summary>
public sealed class HuntLoop77ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void InputPanel_SkipsMissingParentAndResolutionChips() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_InputPanel_UI.cs");
		Assert.That(src, Does.Contain("if (_movableRectTransform == null) return"));
		Assert.That(src, Does.Contain("if (movableParent == null) return"));
		Assert.That(src, Does.Contain("void WireResolutionPreset(Button button, int resolution)"));
		Assert.That(src, Does.Contain("if (button == null) return"));
	}
}
