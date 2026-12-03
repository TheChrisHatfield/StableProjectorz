using System.IO;
using NUnit.Framework;
using spz;

namespace Spz.EditorTests {

	/// <summary>
	/// Version popup CURRENT FEATURES must show the installed-build inventory, not a changelog.
	/// </summary>
	public class VersionPopupCurrentFeaturesContractTests {

		static string Read(params string[] parts) =>
			File.ReadAllText(Path.Combine(parts));

		[Test]
		public void RichText_ListsCurrentProductCapabilities() {
			string body = VersionPopup_CurrentFeatures.RichText;
			Assert.That(body, Does.Contain("Download Manager 2"));
			Assert.That(body, Does.Contain("SPZ MCP"));
			Assert.That(body, Does.Contain("Forge Neo"));
			Assert.That(body, Does.Contain("Paint tab"));
			Assert.That(body, Does.Contain("Bundled add-ons (10)"));
			Assert.That(body, Does.Contain("Cloud Inference"));
			Assert.That(body, Does.Contain("GPU Flow"));
			Assert.That(body, Does.Contain("Multi View Z"));
			Assert.That(body, Does.Contain("5555"));
			Assert.That(body, Does.Contain("5557"));
			// Must not present as a version changelog header style for 2.4.x history.
			Assert.That(body, Does.Not.Contain("<b>Version 2.4"));
		}

		[Test]
		public void VersionPopupPanel_AppliesCurrentFeaturesOnUpToDatePath() {
			string src = Read("Assets", "_gm", "Features", "Intro Panels", "Version Popup UI", "VersionPopupPanel_UI.cs");
			Assert.That(src, Does.Contain("VersionPopup_CurrentFeatures.RichText"));
			Assert.That(src, Does.Contain("CURRENT FEATURES:"));
		}
	}
}
