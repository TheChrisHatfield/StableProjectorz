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
	}
}
