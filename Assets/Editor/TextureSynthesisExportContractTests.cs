using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Texture-synthesis headless UV export must be catalogued, deferred, and fail-closed like other texture writes.
/// </summary>
public sealed class TextureSynthesisExportContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ToPathExport_IsLongRunningAndDeferred() {
		string sock = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("spz.cmd.export_projection_textures_to_path"));
		Assert.That(
			Addon_SocketServer.DefersResponseUntilProjectSaveIdle("spz.cmd.export_projection_textures_to_path"),
			Is.True,
			"Add-on must not see success before the PNG hits disk.");
		string spz = Read("Assets", "StreamingAssets", "AddonSystem", "spz.py");
		int longOps = spz.IndexOf("_LONG_OP_METHODS", System.StringComparison.Ordinal);
		Assert.That(longOps, Is.GreaterThanOrEqualTo(0));
		string longBody = spz.Substring(longOps, System.Math.Min(900, spz.Length - longOps));
		Assert.That(longBody, Does.Contain("spz.cmd.export_projection_textures_to_path"),
			"Python client must not use the 5s default timeout while Unity waits for Save_MGR idle.");
	}

	[Test]
	public void HttpToPath_WaitsAndUsesLastTextureDialogExportSucceeded() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs");
		int i = src.IndexOf("case \"projection_textures_to_path\"", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0), "REST must expose the same headless export as TCP.");
		string body = src.Substring(i, System.Math.Min(1600, src.Length - i));
		Assert.That(body, Does.Contain("WaitForProjectSaveIdle_offMainThread"));
		Assert.That(body, Does.Contain("LastTextureDialogExportSucceeded"));
		Assert.That(body, Does.Contain("texture_base_path"));
		Assert.That(body, Does.Contain("is_dilate bool required"));
	}

	[Test]
	public void SaveMgr_HeadlessProjectionExportExists() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain("public bool ExportProjectionTexturesToPath"));
		Assert.That(src, Does.Contain("overwriteExisting: true"));
	}

	[Test]
	public void FastPath_IsGeneratingIncludesPrep() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		int start = src.IndexOf("public bool IsGenerating(", System.StringComparison.Ordinal);
		int end = src.IndexOf("public bool IsSDConnected(", start, System.StringComparison.Ordinal);
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Contain("_finalPreparations_beforeGen"));
	}

	[Test]
	public void Addon_ExportUvUsesRememberedMapSlotNotLastPreviewFile() {
		string init = Read("Assets", "StreamingAssets", "Addons", "TextureSynthesisSPZ", "__init__.py");
		Assert.That(init, Does.Contain("_restore_existing_map_previews("));
		Assert.That(init, Does.Contain("\"last_map_key\""));
		Assert.That(init, Does.Contain("_remembered_map_key("));
		Assert.That(init, Does.Contain("def _encode_pack_worker("));
		Assert.That(init, Does.Contain("def _export_current_worker("));
		Assert.That(init, Does.Contain("epoch != _run_epoch"));
		Assert.That(init, Does.Contain("TCP can return success a beat before the PNG is visible"));
		Assert.That(init, Does.Contain("Do not let `hero_ao` steal `hero_albedo.png`."));
		Assert.That(init, Does.Contain("If the busy flag is never sampled, fail closed"),
			"Missing the busy flag must not export the previous UV onto this map.");
	}

	[Test]
	public void Addon_ExportFoldoutOffersPillowInstallOrInfo() {
		string init = Read("Assets", "StreamingAssets", "Addons", "TextureSynthesisSPZ", "__init__.py");
		Assert.That(init, Does.Contain("def install_texture_lora("));
		Assert.That(init, Does.Contain("def _ensure_texture_lora_ready("));
		Assert.That(init, Does.Contain("def pillow_info("));
		Assert.That(init, Does.Contain("Install Pillow"));
		Assert.That(init, Does.Contain("Pillow installed (info)"));
		Assert.That(init, Does.Contain("_el[\"pillow_status\"]"));
		Assert.That(init, Does.Contain("def _refresh_pillow_indicator("));
		Assert.That(init, Does.Contain("Installed — full PBR encode"));
		Assert.That(init, Does.Contain("Not installed — maps copy names only"));
		Assert.That(init, Does.Contain("_el[\"pillow_action\"]"));
		Assert.That(init, Does.Contain("read_only=True"));
		Assert.That(init, Does.Contain("\"-m\", \"pip\", \"install\", \"pillow\""));
		Assert.That(init, Does.Contain("def uninstall_pillow("));
		Assert.That(init, Does.Contain("Uninstall Pillow"));
		Assert.That(init, Does.Contain("_el[\"pillow_uninstall\"]"));
		Assert.That(init, Does.Contain("\"uninstall\", \"-y\", \"pillow\""));
		Assert.That(init, Does.Contain("def _pillow_pkg_present("));
		Assert.That(init, Does.Contain("encoding=\"utf-8\""));
		Assert.That(init, Does.Contain("CREATE_NO_WINDOW"));
	}

	[Test]
	public void AddonUi_CanRelabelButtonsAndLockReadOnlyStatusFields() {
		string ui = Read("Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		Assert.That(ui, Does.Contain("bool readOnly = false"));
		Assert.That(ui, Does.Contain("inputField.readOnly = readOnly"));
		Assert.That(ui, Does.Contain("_uiElementComponents[buttonId] = buttonComponent"));
		int set = ui.IndexOf("public bool SetUIElementValue(", System.StringComparison.Ordinal);
		string setBody = ui.Substring(set, 2200);
		Assert.That(setBody, Does.Contain("component is Button"),
			"pip success must relabel Install Pillow via set_value.");
		string sock = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("read_only"));
	}
}
