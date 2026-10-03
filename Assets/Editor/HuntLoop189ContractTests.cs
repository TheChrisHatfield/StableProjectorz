using System.IO;
using NUnit.Framework;

/// <summary>
/// UV inspect paint must use the same viewport mapping as the warped mesh preview, not 3D screen UV alone.
/// </summary>
public sealed class HuntLoop189ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Object3dBrushShader_UsesUvInspectViewportMapping() {
		string brush = Read("Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader.shader");
		string cginc = Read("Assets", "_gm", "_Core", "Shader_Includes", "UvInspectViewport.cginc");
		string cams = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		string painter = Read("Assets", "_gm", "Features", "Paint", "MaskPainter.cs");

		Assert.That(brush, Does.Contain("UvInspectViewport.cginc"));
		Assert.That(brush, Does.Contain("SPZ_ApplyUvInspectBrushFragCoords"));
		Assert.That(brush, Does.Contain("pibs_input.fragScreenSpaceUV  = fragPaintUV"));
		Assert.That(cginc, Does.Contain("SPZ_MeshUvToViewport01"));
		Assert.That(cams, Does.Contain("PushUvInspectShaderGlobals"));
		Assert.That(painter, Does.Contain("PushUvInspectShaderGlobals"));
	}
}
