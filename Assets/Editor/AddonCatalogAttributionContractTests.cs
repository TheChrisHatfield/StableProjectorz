using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

/// <summary>
/// Shipped Add-on Manager catalog rows must show StableProjectorz authorship, and
/// every pack except SPZ MCP must ship a semver version (MCP version is optional).
/// Spec: docs/delta/20_micro/addon-manager-host-prefs.md (Catalog attribution).
/// </summary>
public sealed class AddonCatalogAttributionContractTests {

	const string FirstPartyAuthor = "StableProjectorz";
	const string McpAddonId = "SpzMcpSPZ";
	const string McpContributors = "StableProjectorz, RedDwarf";

	static string AddonsRoot() {
		return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons"));
	}

	[Test]
	public void ShippedAddonJson_FillsManagerPlacements_AuthorVersionNameDescription() {
		string root = AddonsRoot();
		Assert.That(Directory.Exists(root), Is.True, root);
		string[] dirs = Directory.GetDirectories(root);
		Assert.That(dirs.Length, Is.GreaterThan(0), "Expected bundled add-on folders.");
		var versionRe = new Regex(@"^\d+\.\d+(\.\d+)?$", RegexOptions.CultureInvariant);
		int manifests = 0;
		foreach (string dir in dirs) {
			string jsonPath = Path.Combine(dir, "addon.json");
			if (!File.Exists(jsonPath))
				continue;
			manifests++;
			string id = Path.GetFileName(dir);
			JObject jo = JObject.Parse(File.ReadAllText(jsonPath));
			string displayName = (jo.Value<string>("displayName") ?? "").Trim();
			string description = (jo.Value<string>("description") ?? "").Trim();
			string author = (jo.Value<string>("author") ?? "").Trim();
			string version = (jo.Value<string>("version") ?? "").Trim();
			Assert.That(displayName, Is.Not.Empty,
				id + " must set displayName (row title; otherwise the folder id is shown).");
			Assert.That(description, Is.Not.Empty, id + " must set description (prefs summary).");
			if (string.Equals(id, McpAddonId, System.StringComparison.Ordinal)) {
				Assert.That(author, Is.EqualTo(McpContributors),
					id + " addon.json must list Contributors as " + McpContributors);
			} else {
				Assert.That(author, Is.EqualTo(FirstPartyAuthor),
					id + " addon.json must set author to " + FirstPartyAuthor);
			}
			if (string.Equals(id, McpAddonId, System.StringComparison.Ordinal))
				continue;
			Assert.That(version, Is.Not.Empty, id + " must ship a catalog version.");
			Assert.That(versionRe.IsMatch(version), Is.True,
				id + " version '" + version + "' must be semver (major.minor or major.minor.patch).");
		}
		Assert.That(manifests, Is.GreaterThanOrEqualTo(10),
			"Expected the bundled catalog, not an empty Addons tree.");
	}

	[Test]
	public void EnrichAndPrefs_DefaultAuthorToStableProjectorz_NotEmDash() {
		string mgr = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs"));
		Assert.That(mgr, Does.Contain("info.author = string.IsNullOrWhiteSpace(author) ? \"StableProjectorz\" : author.Trim();"),
			"Empty author after json/bl_info parse must default to StableProjectorz.");

		string ui = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs"));
		Assert.That(ui, Does.Contain("creditLabel + \":  \" + authorDisp"));
		Assert.That(ui, Does.Contain("mcpCredits ? \"Contributors\" : \"Author\""));
		Assert.That(ui, Does.Contain("? addonInfo.author.Trim() : \"StableProjectorz\""),
			"Prefs Author/Contributors line must not fall back to an em dash for missing author.");
		int authorDisp = ui.IndexOf("string authorDisp", System.StringComparison.Ordinal);
		Assert.That(authorDisp, Is.GreaterThan(0));
		string authorDispSnippet = ui.Substring(authorDisp, System.Math.Min(220, ui.Length - authorDisp));
		Assert.That(authorDispSnippet, Does.Not.Contain("\"—\""),
			"Do not display Author: — for catalog rows.");
	}
}
