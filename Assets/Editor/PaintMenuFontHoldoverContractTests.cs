using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

// Paint menu bar font holdover: Nomad -> Restore SPZ must not leave a scaled/divided design size.
public sealed class PaintMenuFontHoldoverContractTests {
	[Test]
	public void PaintLabelDesignBase_DoesNotDivideAuthoredSizeByFontScale() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(Regex.IsMatch(src, @"current\s*/\s*scale"), Is.False,
			"Paint label base must not divide the authored size by the active font_scale");
	}

	[Test]
	public void PaintLabelDesignBase_PrefersBoundChromeDesignPoint() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("GetComponent<SpzUiThemeDesignFontPt>()"),
			"Paint base should read the BoundChrome design point that Restore SPZ writes back");
	}
}
