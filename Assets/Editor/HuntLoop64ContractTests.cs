using System.IO;
using NUnit.Framework;

/// <summary>
/// Collapse used to rebuild layer rows inside the button click. Add and Delete already defer that.
/// </summary>
public sealed class HuntLoop64ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Collapse_DoesNotRebuildRowsInsideTheClick() {
		string panel = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_LayersPanel_UI.cs");
		int start = panel.IndexOf("void OnCollapse()");
		int end = panel.IndexOf("void ScheduleRebuildList()");
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		Assert.That(end, Is.GreaterThan(start));
		string body = panel.Substring(start, end - start);
		Assert.That(body, Does.Contain("CollapseVisibleLayersIntoOne()"));
		Assert.That(body, Does.Not.Contain("RebuildList()"));
		Assert.That(panel, Does.Contain("yield return null"));
	}
}
