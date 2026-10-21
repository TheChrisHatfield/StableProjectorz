using System.IO;
using NUnit.Framework;

/// <summary>
/// A scheduled collapse shows a sticky status before StartCoroutine. If the stack is inactive the
/// coroutine never starts, so that sticky used to stay up and the method still returned success.
/// </summary>
public sealed class CollapseCoroutineStartContractTests {

	[Test]
	public void ScheduledCollapse_ClearsTheStickyWhenTheCoroutineCannotStart() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs"));
		int start = src.IndexOf(
			"_collapseSliceCopyCrt = StartCoroutine(CollapseVisibleLayersIntoOne_GpuScheduledCoroutine(first))");
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		int window = src.IndexOf("NotifyCollapseBegin(amortizedAcrossFrames: false", start);
		Assert.That(window, Is.GreaterThan(start));
		string body = src.Substring(start, window - start);
		int nullAt = body.IndexOf("if (_collapseSliceCopyCrt == null)");
		int endAt = body.IndexOf("NotifyCollapseEnd(false)");
		int falseAt = body.IndexOf("return false");
		int trueAt = body.IndexOf("return true");
		Assert.That(nullAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(endAt, Is.GreaterThan(nullAt));
		Assert.That(falseAt, Is.GreaterThan(endAt));
		Assert.That(trueAt, Is.GreaterThan(falseAt));
	}
}
