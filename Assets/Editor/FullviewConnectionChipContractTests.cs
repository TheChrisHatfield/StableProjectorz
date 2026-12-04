using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Full view keeps the SD SERV "2D" chip visible (it pins onto the Settings gear, including OPEN RIGHT).
/// The strip root must not block viewport input.
/// </summary>
public sealed class FullviewConnectionChipContractTests {

	static string ReadBinderSource() {
		string path = Path.Combine(Application.dataPath, "_gm/Features/Viewport/FullView_OuterPanel_Chrome_Binder.cs");
		Assert.That(File.Exists(path), Is.True, "Missing source file: " + path);
		return File.ReadAllText(path);
	}

	static string MethodSlice(string source, string signature, string nextMemberMarker) {
		int start = source.IndexOf(signature, System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThan(0), "Missing signature: " + signature);
		int end = source.IndexOf(nextMemberMarker, start + signature.Length, System.StringComparison.Ordinal);
		if (end < 0) end = source.Length;
		return source.Substring(start, end - start);
	}

	[Test]
	public void CenterFullView_ConnectionStrip_IsNotHiddenWithTopBar() {
		string src = ReadBinderSource();
		string side = MethodSlice(src, "static void ApplyOuterPanelChromeForSideState(", "static void ApplyRightOuterPanelChrome(");
		Assert.That(side, Does.Contain("bool hideConnectionStrip = false;"),
			"Connection strip stays visible in FULL SRN and OPEN RIGHT; the chip follows the Settings gear.");
		Assert.That(side, Does.Contain("ApplyConnectionStripVisibility(conn.ViewportTopConnectionStrip, hideConnectionStrip);"),
			"Connection strip must go through the visibility helper that keeps its root non-blocking.");
		Assert.That(side, Does.Not.Contain("ApplyCanvasGroupHide(conn.ViewportTopConnectionStrip.gameObject, hideTopAndConnection)"),
			"Old path that hid the SD SERV chip in center full view must be gone.");
	}

	[Test]
	public void ConnectionStrip_RootDoesNotBlockViewportRaycasts() {
		string src = ReadBinderSource();
		string helper = MethodSlice(src, "static void ApplyConnectionStripVisibility(", "static void ApplyCanvasGroupHide(");
		Assert.That(helper, Does.Contain("rootGraphic.raycastTarget = false;"),
			"The stretched strip root must not swallow paint/viewport clicks; only child chips should take input.");
	}
}
