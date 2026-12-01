using System;
using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Project load restores ART gens from JSON, then mesh import announces start on a later frame
/// (after Assimp succeeds). If that start uses keep-art=false, ART projections/UV textures are
/// disposed — empty ART tab and a white untextured mesh.
/// </summary>
public sealed class ProjectLoadKeepsArtIconsContractTests {

	static string Read(params string[] parts) {
		string path = Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts));
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void ProjectLoadSetsKeepAllImportingInfoBeforeTryLoad() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		int load = src.IndexOf("public bool Load( StableProjectorz_SL sl )", StringComparison.Ordinal);
		Assert.That(load, Is.GreaterThan(0));
		int awake = src.IndexOf("void Awake(){", load, StringComparison.Ordinal);
		string body = src.Substring(load, awake - load);
		int keep = body.IndexOf("KeepAllForProjectRestore()", StringComparison.Ordinal);
		int tryLoad = body.IndexOf("TryLoad(", StringComparison.Ordinal);
		Assert.That(keep, Is.GreaterThan(0), "project load must mark ART/AO as keep-before-wipe");
		Assert.That(tryLoad, Is.GreaterThan(keep), "keep flags must be set before the deferred import starts");
	}

	[Test]
	public void KeepAllForProjectRestoreIsAllTrue() {
		var info = ModelsHandler_ImporingInfo.KeepAllForProjectRestore();
		Assert.That(info.isKeep_Art2D_Icons, Is.True);
		Assert.That(info.isKeep_ArtBG_Icons, Is.True);
		Assert.That(info.isKeep_AO_Icons, Is.True);
	}

	[Test]
	public void UserMeshImportDefaultStillWipesArtWhenKeepFalse() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		int i = src.IndexOf("void On_will_import_3d_model(", StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		int end = src.IndexOf("void OnUpdate_evenIfDisabled(", i, StringComparison.Ordinal);
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("if(info.isKeep_Art2D_Icons){ return; }"));
		Assert.That(body, Does.Contain("SD_ProjTextures"));
		Assert.That(body, Does.Contain("UvTextures_FromFile"));
		Assert.That(body, Does.Contain("DisposeGenerationData"));
	}

	[Test]
	public void ProjectRestoreDoesNotCreateImportedMaterialTextures() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs");
		int i = src.IndexOf("void OnUDIMsProgress01(", StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		int end = src.IndexOf("void OnImportComplete()", i, StringComparison.Ordinal);
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("bool isProjectRestore = _modelsHandler_SL != null;"));
		int complete = body.IndexOf("OnImportComplete();", StringComparison.Ordinal);
		int create = body.IndexOf("CreateImportedTextures(rootObj)", StringComparison.Ordinal);
		Assert.That(complete, Is.GreaterThan(0));
		Assert.That(create, Is.GreaterThan(complete));
		Assert.That(body, Does.Contain("if (!isProjectRestore)"));
	}

	[Test]
	public void FileImportLoadsSiblingExchangeAlbedoWhenFbxHasNoMainTex() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs");
		Assert.That(src, Does.Contain("TryLoadSiblingExchangeAlbedo"));
		Assert.That(src, Does.Contain("_path_recentlyImported"));
		Assert.That(src, Does.Contain(".fbm"));
		Assert.That(src, Does.Contain("_BaseMap"));
		Assert.That(src, Does.Contain("IsPlaceholderAssimpTexture"));
		Assert.That(src, Does.Contain("_path_pendingAlbedo"));
		Assert.That(src, Does.Contain("_albedoForThisImport"));
		Assert.That(src, Does.Contain("SetPendingExchangeAlbedo"));
		Assert.That(src, Does.Contain("ApplyAlbedoToImportedRenderers"));
		Assert.That(src, Does.Contain("TryLoadImageFileAsAlbedo"));
		Assert.That(src, Does.Contain("IsPlaceholderAssimpTexture(tex)"));
	}

	[Test]
	public void EachImportConsumesPendingAlbedoSoTheNextMeshStartsClean() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs");
		int i = src.IndexOf("public void ImportModel_via_Filepath(", StringComparison.Ordinal);
		int end = src.IndexOf("IEnumerator ImportRoutine(", i, StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(i));
		string entry = src.Substring(i, end - i);
		Assert.That(entry, Does.Contain("BeginImportTextureState();"),
			"handshake PNG must be captured at import start, then pending cleared");
		Assert.That(src, Does.Contain("void BeginImportTextureState()"));
		Assert.That(src, Does.Contain("void ClearImportTextureState()"));
		int bind = src.IndexOf("void BindExchangeAlbedosBeforeUdimScan(", StringComparison.Ordinal);
		int create = src.IndexOf("void CreateImportedTextures(", StringComparison.Ordinal);
		Assert.That(bind, Is.GreaterThan(0));
		Assert.That(create, Is.GreaterThan(bind));
		string bindBody = src.Substring(bind, create - bind);
		Assert.That(bindBody, Does.Contain("TryLoadAllSiblingExchangeAlbedos(_albedoForThisImport"),
			"UDIM bind must use this import's albedo, not leftover pending");
		Assert.That(bindBody, Does.Not.Contain("TryLoadAllSiblingExchangeAlbedos(_path_pendingAlbedo"));
		string createBody = src.Substring(create, Math.Min(900, src.Length - create));
		Assert.That(createBody, Does.Contain("TryLoadAllSiblingExchangeAlbedos(_albedoForThisImport"));
		int progress = src.IndexOf("void OnUDIMsProgress01(", StringComparison.Ordinal);
		int progressEnd = src.IndexOf("void OnImportComplete()", progress, StringComparison.Ordinal);
		string progressBody = src.Substring(progress, progressEnd - progress);
		Assert.That(progressBody, Does.Contain("finally"));
		Assert.That(progressBody, Does.Contain("ClearImportTextureState();"),
			"a throw while applying this mesh's albedo must not leave it for the next import");
	}

	[Test]
	public void GoFileImportWipesPriorArtUvMaps() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		int i = src.IndexOf("public bool TryImportModelFromFile(", StringComparison.Ordinal);
		int end = src.IndexOf("public void SetPendingExchangeAlbedo(", i, StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(i));
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("ImportModel_via_Filepath( absolutePath, keep_art_icons: false )"),
			"sequential GO/FBX imports must not keep the previous mesh's UV/ART maps");
	}
}
