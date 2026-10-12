using System.IO;
using NUnit.Framework;

/// <summary>Prompt image-search threw when the field or button was missing, and did not encode the query.</summary>
public sealed class HuntLoop658ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptWebFind_GuardsMissingRefsAndEncodesQuery() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_PromptWord_WebFind.cs");
		Assert.That(src, Does.Contain("if (_button != null)"));
		Assert.That(src, Does.Contain("if (_image != null)"));
		Assert.That(src, Does.Contain("if(_myPrompt == null || !_myPrompt.isFocused)"));
		Assert.That(src, Does.Contain("Uri.EscapeDataString(_latestSelected_text)"));
		Assert.That(src, Does.Not.Contain("Replace(\" \", \"+\")"));
	}
}
