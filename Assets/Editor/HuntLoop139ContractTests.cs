using System.IO;
using NUnit.Framework;

/// <summary>
/// UV inspect mode must share SD viewport paint wiring (brush strip, painters, cursor).
/// </summary>
public sealed class HuntLoop139ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DimensionModeMgr_ExposesSdAndUvPaintGate() {
		string body = Read("Assets", "_gm", "Layouts", "Viewport (MainView)", "DimensionMode_MGR.cs");
		Assert.That(body, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(body, Does.Contain("DimensionMode.dim_uv"));
		Assert.That(body, Does.Contain("DimensionMode.dim_sd"));
	}

	[Test]
	public void PaintersAndWorkflowStrip_UseAllowsSdViewportPaint() {
		string inpaint = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		string proj = Read("Assets", "_gm", "Features", "Paint", "ProjectionsMasking", "Projections_MaskPainter.cs");
		string opts = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "SD_WorkflowOptionsRibbon_UI.cs");
		string cursor = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "Cursor_UI.cs");

		Assert.That(inpaint, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(proj, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(opts, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(cursor, Does.Not.Contain("case DimensionMode.dim_uv:\n                hideCursor = true;"));
	}
}
