using System.IO;
using NUnit.Framework;

/// <summary>
/// UV inspect and the object brush share one layout clip function. Stroke endpoints stay in viewport 0–1;
/// the brush lerps each texel from 3D screen space to that layout when warp is up.
/// </summary>
public sealed class HuntLoop189ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UvInspect_BrushUsesSameLayoutClipAsPreview() {
		string brush = Read("Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader.shader");
		string preview = Read("Assets", "_gm", "Features", "Camera", "View", "PreviewWithWireframe.shader");
		string cams = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		string space = Read("Assets", "_gm", "_Core", "Shader_Includes", "SpvUvInspectBrushSpace.cginc");

		Assert.That(preview, Does.Contain("return SpvUvInspectLayoutClipPos(uv)"));
		Assert.That(preview, Does.Contain("lerp(IN[0].projectionSpaceVertex, uv_pos, _GLOBAL_WarpIntoUVSpace01)"));
		Assert.That(cams, Does.Contain("Shader.SetGlobalFloat(\"_GLOBAL_WarpIntoUVSpace01\", warp_into_uv01)"));
		Assert.That(space, Does.Contain("SpvUvInspectLayoutClipPos"));
		Assert.That(brush, Does.Contain("SpvBrushTestScreenPos"));
		Assert.That(brush, Does.Contain("float2 screen3d = i.fragScreenSpaceUV.xy;"));
		Assert.That(brush, Does.Not.Contain("i.fragScreenSpaceUV.xy / i.fragScreenSpaceUV.w"));
		Assert.That(brush, Does.Contain("pibs_input.fragScreenSpaceUV  = brushTestScreen"));
		string brushFallback = Read("Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader_NoConservativeRaster.shader");
		Assert.That(brushFallback, Does.Contain("float2 screen3d = i.fragScreenSpaceUV.xy;"));
		Assert.That(brushFallback, Does.Not.Contain("i.fragScreenSpaceUV.xy / i.fragScreenSpaceUV.w"));
	}
}
