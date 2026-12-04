using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// Scatter / tip-angle must stay per tool (Paint / Smudge / Erase) across switching, save and load.
/// Covers the slot routing in <see cref="BrushRibbon_UI_Size"/> and its save-data fields.
/// </summary>
public sealed class BrushStampToolSlotPersistenceTests {

	[Test]
	public void PerToolScatter_SurvivesSaveAndLoad() {
		var hostGo = new GameObject("StampSlotSaveHost");
		var host = hostGo.AddComponent<BrushRibbon_UI_Size>();
		try {
			host.AdoptStampTool(BrushToolMode.Paint);
			host.SetScatterMode(BrushScatterMode.Light);
			host.SwitchStampToolSettings(BrushToolMode.Erase);
			host.SetScatterMode(BrushScatterMode.Medium);

			var sl = new BrushRibbon_UI_SL();
			host.Save(sl);

			var loadGo = new GameObject("StampSlotLoadHost");
			var loaded = loadGo.AddComponent<BrushRibbon_UI_Size>();
			try {
				loaded.Load(sl);
				loaded.AdoptStampTool(BrushToolMode.Paint);
				Assert.That(loaded.scatterMode, Is.EqualTo(BrushScatterMode.Light), "Paint keeps its own scatter");
				loaded.SwitchStampToolSettings(BrushToolMode.Erase);
				Assert.That(loaded.scatterMode, Is.EqualTo(BrushScatterMode.Medium), "Erase keeps its own scatter");
			} finally {
				Object.DestroyImmediate(loadGo);
			}
		} finally {
			Object.DestroyImmediate(hostGo);
		}
	}

	[Test]
	public void Load_BeforeAdopt_AssignsValuesToTheActiveToolSlot() {
		var sl = new BrushRibbon_UI_SL {
			maskBrush_scatterModeByTool = new[] { (int)BrushScatterMode.Light, 0, (int)BrushScatterMode.Medium },
			maskBrush_tipAngleModeByTool = new[] { 0, 0, 0 },
			maskBrush_scatterMode = (int)BrushScatterMode.Light,
			maskBrush_tipAngleMode = 0
		};

		var go = new GameObject("StampSlotOrderHost");
		var host = go.AddComponent<BrushRibbon_UI_Size>();
		try {
			// Startup order can be Load -> Adopt (Erase active). Erase must show Erase's own value, not Paint's.
			host.Load(sl);
			host.AdoptStampTool(BrushToolMode.Erase);
			Assert.That(host.scatterMode, Is.EqualTo(BrushScatterMode.Medium));
			host.SwitchStampToolSettings(BrushToolMode.Paint);
			Assert.That(host.scatterMode, Is.EqualTo(BrushScatterMode.Light));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void LegacySave_WithoutPerToolFields_SeedsEveryTool() {
		var sl = new BrushRibbon_UI_SL { maskBrush_scatterMode = (int)BrushScatterMode.Light };

		var go = new GameObject("StampSlotLegacyHost");
		var host = go.AddComponent<BrushRibbon_UI_Size>();
		try {
			host.AdoptStampTool(BrushToolMode.Paint);
			host.Load(sl);
			Assert.That(host.scatterMode, Is.EqualTo(BrushScatterMode.Light));
			host.SwitchStampToolSettings(BrushToolMode.Erase);
			Assert.That(host.scatterMode, Is.EqualTo(BrushScatterMode.Light), "legacy value applies to Erase too");
		} finally {
			Object.DestroyImmediate(go);
		}
	}
}
