using System.IO;
using NUnit.Framework;

/// <summary>Skybox reconstruction dispatched with a missing shader or a zero thread group.</summary>
public sealed class HuntLoop595ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SkyboxRebuild_StopsWhenShaderOrThreadGroupIsMissing() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "SkyboxReconstruction.cs");
		Assert.That(src, Does.Contain("if (computeShader == null || reflectionTexture == null) return;"));
		Assert.That(src, Does.Contain("threadGroupSizeX == 0 || threadGroupSizeY == 0"));
		Assert.That(src, Does.Contain("if (panoShader == null || cubeShader == null) return;"));
	}
}
