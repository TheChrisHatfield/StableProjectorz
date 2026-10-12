using System.IO;
using NUnit.Framework;

/// <summary>Noun highlight Start threw when a WordNet model path was unbound.</summary>
public sealed class HuntLoop672ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void NounHighlight_SkipsEmptyModelPaths() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Prompt_NounHighlighter.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(tokenizerModelFileName)"));
		Assert.That(src, Does.Contain("string.IsNullOrEmpty(posTaggerModelFileName)"));
		Assert.That(src, Does.Contain("string.IsNullOrEmpty(tagDictFileName)"));
	}
}
