using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Paint brush-size holder must leave the Gen3D right column (dim_gen_3d) without
	/// deactivating its BrushRibbon_UI_Size script, so [ ] shortcuts and value state keep working.
	/// </summary>
	public class BrushSizeDialGen3dHiddenTests {

		GameObject _go;

		[SetUp]
		public void SetUp() {
			_go = new GameObject("BrushSizeHolder_Test", typeof(RectTransform));
		}

		[TearDown]
		public void TearDown() {
			if (_go != null) Object.DestroyImmediate(_go);
		}

		[Test]
		public void Hidden_in_gen3d_keeps_holder_active_and_out_of_layout() {
			BrushRibbon_UI.SetSizeDialHiddenForGen3D(_go.transform, true);

			var cg = _go.GetComponent<CanvasGroup>();
			var le = _go.GetComponent<LayoutElement>();
			Assert.IsNotNull(cg, "CanvasGroup should be added to hide the holder");
			Assert.AreEqual(0f, cg.alpha, 0.0001f);
			Assert.IsFalse(cg.blocksRaycasts);
			Assert.IsFalse(cg.interactable);
			Assert.IsNotNull(le, "LayoutElement should be added so the column does not reserve a gap");
			Assert.IsTrue(le.ignoreLayout);
			Assert.IsTrue(_go.activeSelf, "Holder must stay active so BrushRibbon_UI_Size Update keeps running");
		}

		[Test]
		public void Shown_outside_gen3d_restores_visibility_and_layout() {
			BrushRibbon_UI.SetSizeDialHiddenForGen3D(_go.transform, true);
			BrushRibbon_UI.SetSizeDialHiddenForGen3D(_go.transform, false);

			var cg = _go.GetComponent<CanvasGroup>();
			var le = _go.GetComponent<LayoutElement>();
			Assert.AreEqual(1f, cg.alpha, 0.0001f);
			Assert.IsTrue(cg.blocksRaycasts);
			Assert.IsTrue(cg.interactable);
			Assert.IsFalse(le.ignoreLayout);
			Assert.IsTrue(_go.activeSelf);
		}

		[Test]
		public void Null_holder_is_a_no_op() {
			Assert.DoesNotThrow(() => BrushRibbon_UI.SetSizeDialHiddenForGen3D(null, true));
		}

		/// <summary>
		/// The SD Paint tools share the Gen3D right-column slot but live in the
		/// "Painting - Workflow_Ribbon container", which nothing fades by dimension.
		/// Every wired SD-only tool must hide in dim_gen_3d, not just the size dial.
		/// </summary>
		[Test]
		public void Gen3d_hides_every_wired_sd_only_tool_and_restores_after() {
			var tools = new List<GameObject>();
			var rib = CreateInactiveRibbonWithStubTools(tools);
			try {
				// Stubs stay inactive (deferred Awake); the hide must be CanvasGroup-only,
				// never SetActive — activeSelf must be unchanged for every tool.
				var activeBefore = tools.ConvertAll(t => t.activeSelf);
				rib.ApplyGen3dToolVisibility(true);
				foreach (var tool in tools) {
					var cg = tool.GetComponent<CanvasGroup>();
					var le = tool.GetComponent<LayoutElement>();
					Assert.IsNotNull(cg, $"{tool.name} needs a CanvasGroup to hide in Gen3D");
					Assert.AreEqual(0f, cg.alpha, 0.0001f, tool.name);
					Assert.IsFalse(cg.blocksRaycasts, tool.name);
					Assert.IsFalse(cg.interactable, tool.name);
					Assert.IsNotNull(le, $"{tool.name} needs ignoreLayout so the column reserves no gap");
					Assert.IsTrue(le.ignoreLayout, tool.name);
				}
				for (int i = 0; i < tools.Count; i++)
					Assert.AreEqual(activeBefore[i], tools[i].activeSelf,
						$"{tools[i].name} hide must not SetActive — the script must keep running");

				rib.ApplyGen3dToolVisibility(false);
				foreach (var tool in tools) {
					var cg = tool.GetComponent<CanvasGroup>();
					var le = tool.GetComponent<LayoutElement>();
					Assert.AreEqual(1f, cg.alpha, 0.0001f, tool.name);
					Assert.IsTrue(cg.blocksRaycasts, tool.name);
					Assert.IsTrue(cg.interactable, tool.name);
					Assert.IsFalse(le.ignoreLayout, tool.name);
				}
			}
			finally {
				Object.DestroyImmediate(rib.gameObject);
				foreach (var tool in tools)
					if (tool != null) Object.DestroyImmediate(tool);
			}
		}

		[Test]
		public void Gen3d_tool_visibility_with_no_wired_tools_is_a_no_op() {
			var host = new GameObject("BrushRibbon_Empty_Test", typeof(RectTransform));
			host.SetActive(false); // deferred Awake — no singleton / binder side effects.
			var rib = host.AddComponent<BrushRibbon_UI>();
			try {
				Assert.DoesNotThrow(() => rib.ApplyGen3dToolVisibility(true));
				Assert.DoesNotThrow(() => rib.ApplyGen3dToolVisibility(false));
			}
			finally {
				Object.DestroyImmediate(host);
			}
		}

		static BrushRibbon_UI CreateInactiveRibbonWithStubTools(List<GameObject> toolsOut) {
			var host = new GameObject("BrushRibbon_AllTools_Test", typeof(RectTransform));
			host.SetActive(false);
			var rib = host.AddComponent<BrushRibbon_UI>();

			WireStub<BrushRibbon_UI_Size>(rib, "_size", toolsOut);
			WireStub<BrushRibbon_UI_Colors>(rib, "_colors", toolsOut);
			WireStub<BrushRibbon_UI_Opacity>(rib, "_opacity", toolsOut);
			WireStub<BrushRibbon_UI_Hardness>(rib, "_hardness", toolsOut);
			WireStub<BrushRibbon_UI_PressureMode>(rib, "_pressureTabletMode", toolsOut);
			WireStub<Toggle>(rib, "_eyeDropperToggle", toolsOut);
			WireStub<BrushRibbon_UI_BucketFill>(rib, "_bucketFill", toolsOut);
			WireStub<BrushRibbon_UI_InvertMask>(rib, "_invertMask", toolsOut);
			WireStub<BrushRibbon_UI_DeleteButton>(rib, "_deleteColorsButton", toolsOut);
			return rib;
		}

		static void WireStub<T>(BrushRibbon_UI rib, string fieldName, List<GameObject> toolsOut) where T : Component {
			var go = new GameObject($"stub_{fieldName}", typeof(RectTransform));
			go.SetActive(false); // deferred Awake on the stub component too.
			var comp = go.AddComponent<T>();
			var field = typeof(BrushRibbon_UI).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
			Assert.IsNotNull(field, $"BrushRibbon_UI.{fieldName} field not found");
			field.SetValue(rib, comp);
			toolsOut.Add(go);
		}
	}
}
