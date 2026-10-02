using System.IO;
using NUnit.Framework;

/// <summary>
/// Workbench prompt coloring treated a missing '&gt;' as a jump to -1 and then continued, which rescanned forever.
/// </summary>
public sealed class HuntLoop78ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void WorkbenchPrompt_SkipsUnclosedColorTags() {
		string src = Read("Assets", "_gm", "Features", "MouseWorkbench", "MouseWorkbench_Prompt.cs");
		Assert.That(src, Does.Contain("int tagEnd = highlightedText.IndexOf('>', i)"));
		Assert.That(src, Does.Not.Contain("i = highlightedText.IndexOf"));
		Assert.That(src, Does.Contain("if (highlightedText == null) return"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(text)) return \"\""));
	}
}
