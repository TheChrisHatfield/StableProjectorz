using System.IO;
using NUnit.Framework;

public sealed class PaintBufferReplaceOrderContractTests {

	[Test]
	public void CompositeTemp_AllocatesBeforeReleasingThePreviousBuffer() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("RenderUdims GetOrCreateCompositeTemp(", System.StringComparison.Ordinal);
		int j = src.IndexOf("RenderUdims GetOrCreateCompositeTempFromBase(", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		Assert.That(j, Is.GreaterThan(i));
		string body = src.Substring(i, j - i);
		Assert.That(body.IndexOf("var next = new RenderUdims", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("previous?.Dispose()", System.StringComparison.Ordinal)));
		Assert.That(body.IndexOf("if (udims == null", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("field = next", System.StringComparison.Ordinal)));
	}

	[Test]
	public void ProjectionMaskToggle_ClearsTheRecursionGuardIfTheCallbackThrows() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_ProjMask_UI.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void OnValueChanged(bool isOn)", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(400, src.Length - i));
		Assert.That(body.IndexOf("onValueChanged?.Invoke(isOn)", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("finally", System.StringComparison.Ordinal)));
		Assert.That(body, Does.Contain("_isDoingCallback = false"));
	}
}
