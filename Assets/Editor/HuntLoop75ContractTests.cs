using System.IO;
using NUnit.Framework;

/// <summary>
/// Collapsible sections started the resize coroutine even when the coroutine host was missing,
/// and the animated path touched header text the instant path already skipped.
/// </summary>
public sealed class HuntLoop75ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CollapsableSection_FallsBackWhenCoroutineHostOrHeaderIsMissing() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Resizing the UI", "CollapsableSection_UI.cs");
		Assert.That(src, Does.Contain("dur <= 0f || Coroutines_MGR.instance == null"));
		Assert.That(src, Does.Contain("BeginOpenClose(true, dur)"));
		Assert.That(src, Does.Contain("if (_myLayoutElement == null || _contents == null || _contentsCanvGroup == null)"));
		Assert.That(src, Does.Contain("if (_headerRibbon_button != null)"));
		Assert.That(src, Does.Not.Contain("Coroutines_MGR.instance.StartCoroutine( ExpandShrink_crtn(_isExpanded, dur) )"));
	}
}
