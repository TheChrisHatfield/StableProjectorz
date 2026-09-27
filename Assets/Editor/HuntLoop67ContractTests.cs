using System.IO;
using NUnit.Framework;

/// <summary>
/// Generate used to mark itself busy, then throw if the input panel or the HTTP result was missing.
/// </summary>
public sealed class HuntLoop67ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Generate_ClearsBusyWhenPanelOrResultIsMissing() {
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		int start = helper.IndexOf("bool Start_GenerationRequest");
		int end = helper.IndexOf("void Finalize_GenerationRequest");
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		Assert.That(end, Is.GreaterThan(start));
		string body = helper.Substring(start, end - start);
		Assert.That(body, Does.Contain("var models = inp != null ? inp.models : null"));
		Assert.That(body, Does.Contain("models == null || string.IsNullOrEmpty(models.selectedModel_name)"));
		Assert.That(body, Does.Contain("_isGeneratingWhat = Generate_RequestingWhat.nothing"));

		Assert.That(helper, Does.Contain("if (result == null)"));
		Assert.That(helper, Does.Contain("if (response == null)"));
		Assert.That(helper, Does.Contain("generation returned no response"));
		Assert.That(helper, Does.Contain("generation response was empty"));
	}
}
