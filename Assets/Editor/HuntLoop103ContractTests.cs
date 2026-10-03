using System.IO;
using NUnit.Framework;

/// <summary>
/// UV brush dispatch assumed the chunk texture existed and the stroke had a non-zero size.
/// </summary>
public sealed class HuntLoop103ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UvBrush_SkipsMissingChunksAndZeroStroke() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ApplyBrushStroke_ToUvMask.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance != null ? Objects_Renderer_MGR.instance.chunksTexture_ref() : null"));
		Assert.That(src, Does.Contain("if (chunksTex == null || currBrushStroke_R8.width < 1 || currBrushStroke_R8.height < 1)"));
	}
}
