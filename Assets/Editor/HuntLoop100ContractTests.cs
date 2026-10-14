using System.IO;
using NUnit.Framework;

/// <summary>
/// Depth-aware blur compared an edges mask to itself and divided by a missing camera far plane.
/// </summary>
public sealed class HuntLoop100ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PreventBlur_ComparesEdgesToOriginalAndSkipsZeroFar() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Depth", "PreventBlur_if_DistanceFromMask.cs");
		Assert.That(src, Does.Contain("screenMask_edges.width == screenMask_original.width"));
		Assert.That(src, Does.Not.Contain("screenMask_edges.width == screenMask_edges.width"));
		Assert.That(src, Does.Contain("float invFarPlane = far > 0.0001f ? 1.0f / far : 0f;"));
		Assert.That(src, Does.Contain("if (screenMask.width < 1 || screenMask.height < 1) return;"));
		int made = src.IndexOf("madeEdges = true", System.StringComparison.Ordinal);
		int dispatch = src.IndexOf("Dispatch(kernelHandle", System.StringComparison.Ordinal);
		int fin = src.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(made, Is.GreaterThan(0));
		Assert.That(dispatch, Is.GreaterThan(made));
		Assert.That(fin, Is.GreaterThan(dispatch));
		Assert.That(src.Substring(fin), Does.Contain("if (madeEdges)"));
		Assert.That(src.Substring(fin), Does.Contain("ReleaseTemporary(screenMask_edges)"));
		int feather = src.IndexOf("void FeatherBlurredMask(", System.StringComparison.Ordinal);
		Assert.That(feather, Is.GreaterThan(fin));
		string featherBody = src.Substring(feather);
		int featherDispatch = featherBody.IndexOf("Dispatch(kernelHandle", System.StringComparison.Ordinal);
		int featherFinally = featherBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(featherDispatch, Is.GreaterThan(0));
		Assert.That(featherFinally, Is.GreaterThan(featherDispatch));
		Assert.That(featherBody.Substring(featherFinally), Does.Contain("ReleaseTemporary(screenMask_blurred_cpy)"));
	}
}
