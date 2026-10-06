using System.IO;
using NUnit.Framework;

/// <summary>CPU layer collapse indexed an empty visible list and read a missing slice.</summary>
public sealed class HuntLoop555ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CollapseCpu_RejectsEmptyStackAndNullSlices() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs");
		Assert.That(src, Does.Contain("visibleLayers == null || visibleLayers.Count == 0"));
		Assert.That(src, Does.Contain("if (w < 1 || h < 1 || slices < 1)"));
		Assert.That(src, Does.Contain("if (layerSlices == null || s >= layerSlices.Count) continue;"));
		Assert.That(src, Does.Contain("if (sliceTex == null) continue;"));
	}
}
