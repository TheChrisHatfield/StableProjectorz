using System;
using System.IO;
using NUnit.Framework;
using spz.NeuMatEx;

public sealed class NeuMatExSessionPersistContractTests {

	[SetUp]
	public void ClearRegistry() { NeuMatExExtractRegistry.ClearAll(); }

	[TearDown]
	public void ClearRegistryAfter() { NeuMatExExtractRegistry.ClearAll(); }

	static string TempProjectDir() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-wire-" + Path.GetRandomFileName());
		Directory.CreateDirectory(dir);
		return dir;
	}

	static string Fp(string s) => NeuMatExExtractRegistry.Fingerprint(System.Text.Encoding.UTF8.GetBytes(s));

	static NeuMatExSessionPersistJob ProjectJob(string dir) => new NeuMatExSessionPersistJob {
		ProjectOpen = true,
		ProjectNeuMatExFolder = dir,
		MeshFileName = "mesh",
		DecoderIdSha256 = "sha256:abcdef0123456789aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
		PackageJson = "{\"ok\":true}"
	};

	[Test]
	public void ProjectSave_WritesRegistryBesidePackage() {
		string dir = TempProjectDir();
		try {
			NeuMatExExtractRegistry.Register(Fp("wire-a"));
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(ProjectJob(dir));
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(File.Exists(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName)), Is.True);
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void SaveMgrBusy_WritesNothing_NoRegistryFile() {
		string dir = TempProjectDir();
		try {
			NeuMatExExtractRegistry.Register(Fp("wire-b"));
			NeuMatExSessionPersistJob job = ProjectJob(dir);
			job.SaveMgrBusy = true;
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(job);
			Assert.That(r.Ok, Is.False);
			Assert.That(Directory.GetFiles(dir).Length, Is.EqualTo(0));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void BindAfterLoad_RestoresRegistry() {
		string dir = TempProjectDir();
		try {
			string fp = Fp("wire-c");
			NeuMatExExtractRegistry.Register(fp);
			NeuMatExSessionPersistResult saved = NeuMatExSessionPersist.Run(ProjectJob(dir));
			Assert.That(saved.Ok, Is.True, saved.Error);

			NeuMatExExtractRegistry.ClearAll();
			NeuMatExSessionPersistResult bound = NeuMatExSessionPersist.BindAfterLoad(saved.WrittenPath);
			Assert.That(bound.Ok, Is.True, bound.Error);
			Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.True);
			Assert.That(NeuMatExExtractRegistry.IsRegistered(Fp("never-extracted")), Is.False,
				"TTO must still refuse unregistered fingerprints");
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void ProjectFolderFor_IsSiblingNeuMatExFolder() {
		string spz = Path.Combine("C:", "proj", "Hero.spz");
		Assert.That(NeuMatExSessionPersist.ProjectFolderFor(spz),
			Is.EqualTo(Path.Combine("C:", "proj", "NeuMatEx")));
		Assert.That(NeuMatExSessionPersist.ProjectFolderFor(string.Empty), Is.EqualTo(string.Empty));
	}

	[Test]
	public void BindFolderAfterLoad_NoProjectFolder_SessionOnly_Ok() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindFolderAfterLoad(
			Path.Combine(Path.GetTempPath(), "neumatex-absent-" + Path.GetRandomFileName()), false);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
	}

	[Test]
	public void BindFolderAfterLoad_SaveMgrBusy_FailsClosed() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindFolderAfterLoad(string.Empty, true);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("busy"));
	}

	[Test]
	public void BindFolderAfterLoad_RestoresRegistryFromFolder() {
		string dir = TempProjectDir();
		try {
			string fp = Fp("wire-folder");
			NeuMatExExtractRegistry.Register(fp);
			Assert.That(NeuMatExExtractRegistryPersist.Save(dir).Ok, Is.True);
			NeuMatExExtractRegistry.ClearAll();
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindFolderAfterLoad(dir, false);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(NeuMatExExtractRegistry.IsRegistered(fp), Is.True);
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void BindFolderAfterLoad_MalformedRegistry_FailsClosed() {
		string dir = TempProjectDir();
		try {
			File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName), "{ bad");
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindFolderAfterLoad(dir, false);
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("registry load failed"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void SaveManager_DoLoadProject_CallsBindFolderAfterLoad() {
		// Source contract: the load path must call the bind (Save_MGR is a MonoBehaviour, not unit-testable here).
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/Save Load Import Export/Save_MGR.cs"));
		int load = src.IndexOf("public void DoLoadProject(string filepath)", StringComparison.Ordinal);
		Assert.That(load, Is.GreaterThanOrEqualTo(0));
		int helper = src.IndexOf("void RestoreNeuMatExRegistryAfterLoad(", System.StringComparison.Ordinal);
		Assert.That(helper, Is.GreaterThanOrEqualTo(0));
		Assert.That(src.Substring(load, helper - load), Does.Contain("RestoreNeuMatExRegistryAfterLoad();"));
		string helperBody = src.Substring(helper, System.Math.Min(700, src.Length - helper));
		Assert.That(helperBody, Does.Contain("NeuMatExSessionPersist.BindFolderAfterLoad("));
		Assert.That(helperBody, Does.Contain("NeuMatExSessionPersist.ProjectFolderFor("));
	}

	// cmp-36: manifest writes follow the same guards as packages.
	[Test]
	public void WriteManifest_ProjectFolder_WritesFile() {
		string dir = TempProjectDir();
		try {
			var job = new NeuMatExSessionPersistJob { ProjectOpen = true, ProjectNeuMatExFolder = dir };
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.WriteManifest(job, "extract_mvp_bind.json", "{\"bind\":true}");
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeProjectNeuMatEx));
			Assert.That(File.ReadAllText(r.WrittenPath), Is.EqualTo("{\"bind\":true}"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void WriteManifest_NoProject_SessionOnly_WritesNothing() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.WriteManifest(
			new NeuMatExSessionPersistJob { ProjectOpen = false }, "extract_mvp_bind.json", "{}");
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
		Assert.That(r.WrittenPath, Is.Empty);
	}

	[Test]
	public void WriteManifest_BusyOrAppData_FailsClosed() {
		string dir = TempProjectDir();
		try {
			var busy = new NeuMatExSessionPersistJob { ProjectOpen = true, ProjectNeuMatExFolder = dir, SaveMgrBusy = true };
			Assert.That(NeuMatExSessionPersist.WriteManifest(busy, "a.json", "{}").Ok, Is.False);
			var appData = new NeuMatExSessionPersistJob { ProjectOpen = true, ProjectNeuMatExFolder = dir, WriteAppDataBackup = true };
			Assert.That(NeuMatExSessionPersist.WriteManifest(appData, "a.json", "{}").Ok, Is.False);
			Assert.That(Directory.GetFiles(dir).Length, Is.EqualTo(0));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	// cmp-33: project save copies the NeuMatEx/ sibling with the .spz.
	[Test]
	public void CopyFolderForSave_CopiesFilesAndSubfolders() {
		string root = TempProjectDir();
		try {
			string srcSpz = Path.Combine(root, "A", "Hero.spz");
			string dstSpz = Path.Combine(root, "B", "Hero.spz");
			string srcNmx = Path.Combine(root, "A", "NeuMatEx");
			Directory.CreateDirectory(Path.Combine(srcNmx, "sub"));
			File.WriteAllText(Path.Combine(srcNmx, "extract_registry.json"), "{}");
			File.WriteAllText(Path.Combine(srcNmx, "sub", "pkg.json"), "{\"p\":1}");

			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.CopyFolderForSave(srcSpz, dstSpz, false);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.Stage, Is.EqualTo("copied_project_neumatex"));
			string dstNmx = Path.Combine(root, "B", "NeuMatEx");
			Assert.That(File.ReadAllText(Path.Combine(dstNmx, "extract_registry.json")), Is.EqualTo("{}"));
			Assert.That(File.ReadAllText(Path.Combine(dstNmx, "sub", "pkg.json")), Is.EqualTo("{\"p\":1}"));
		} finally {
			Directory.Delete(root, true);
		}
	}

	[Test]
	public void CopyFolderForSave_NoSourceFolder_SessionOnly_CreatesNothing() {
		string root = TempProjectDir();
		try {
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.CopyFolderForSave(
				Path.Combine(root, "A", "Hero.spz"), Path.Combine(root, "B", "Hero.spz"), false);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
			Assert.That(Directory.Exists(Path.Combine(root, "B", "NeuMatEx")), Is.False);
		} finally {
			Directory.Delete(root, true);
		}
	}

	[Test]
	public void CopyFolderForSave_SameFolder_NoOp() {
		string root = TempProjectDir();
		try {
			string spz = Path.Combine(root, "Hero.spz");
			Directory.CreateDirectory(Path.Combine(root, "NeuMatEx"));
			File.WriteAllText(Path.Combine(root, "NeuMatEx", "extract_registry.json"), "{}");
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.CopyFolderForSave(spz, spz, false);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.Stage, Is.EqualTo("same_folder_no_copy"));
		} finally {
			Directory.Delete(root, true);
		}
	}

	[Test]
	public void CopyFolderForSave_SaveMgrBusy_FailsBeforeCopy() {
		string root = TempProjectDir();
		try {
			string srcNmx = Path.Combine(root, "A", "NeuMatEx");
			Directory.CreateDirectory(srcNmx);
			File.WriteAllText(Path.Combine(srcNmx, "x.json"), "{}");
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.CopyFolderForSave(
				Path.Combine(root, "A", "Hero.spz"), Path.Combine(root, "B", "Hero.spz"), true);
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("busy"));
			Assert.That(Directory.Exists(Path.Combine(root, "B", "NeuMatEx")), Is.False);
		} finally {
			Directory.Delete(root, true);
		}
	}

	[Test]
	public void CopyFolderForSave_EmptyDestination_Fails() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.CopyFolderForSave("C:/x/A.spz", string.Empty, false);
		Assert.That(r.Ok, Is.False);
	}

	[Test]
	public void SaveProject_Source_CopiesNeuMatExBeforeLastSaveUpdate() {
		// Source contract: the save path captures the previous project path and copies before it is replaced.
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/Save Load Import Export/ProjectSaveLoad_Helper.cs"));
		int copy = src.IndexOf("NeuMatExSessionPersist.CopyFolderForSave(", StringComparison.Ordinal);
		int update = src.IndexOf("_last_saveFilepath = saveFile;", StringComparison.Ordinal);
		Assert.That(copy, Is.GreaterThanOrEqualTo(0));
		Assert.That(update, Is.GreaterThan(copy), "copy must run before _last_saveFilepath changes");
		Assert.That(src.IndexOf("string nmxSourceSpz = _last_saveFilepath;", StringComparison.Ordinal),
			Is.GreaterThanOrEqualTo(0));
	}

	[Test]
	public void BindAfterLoad_LoadMgrBusy_FailsClosed() {
		string dir = TempProjectDir();
		try {
			NeuMatExSessionPersistResult saved = NeuMatExSessionPersist.Run(ProjectJob(dir));
			Assert.That(saved.Ok, Is.True, saved.Error);
			NeuMatExSessionPersistResult bound = NeuMatExSessionPersist.BindAfterLoad(saved.WrittenPath, loadMgrBusy: true);
			Assert.That(bound.Ok, Is.False);
			Assert.That(bound.Error, Does.Contain("loading"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void BindAfterLoad_MalformedRegistry_FailsClosed() {
		string dir = TempProjectDir();
		try {
			NeuMatExSessionPersistResult saved = NeuMatExSessionPersist.Run(ProjectJob(dir));
			Assert.That(saved.Ok, Is.True, saved.Error);
			File.WriteAllText(Path.Combine(dir, NeuMatExExtractRegistryPersist.FileName), "not json {");
			NeuMatExSessionPersistResult bound = NeuMatExSessionPersist.BindAfterLoad(saved.WrittenPath);
			Assert.That(bound.Ok, Is.False);
			Assert.That(bound.Error, Does.Contain("registry load failed"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	// t9 loop 19: decoder_id from RPC params goes into the package filename. A value with path separators must be
	// refused before any write, not reach File.WriteAllText as a traversal.
	[Test]
	public void Q_Loop19_DecoderIdWithPathSeparators_RefusedBeforeWrite() {
		string dir = TempProjectDir();
		try {
			NeuMatExSessionPersistJob job = ProjectJob(dir);
			job.DecoderIdSha256 = "sha256:..\\..\\xy";
			NeuMatExSessionPersistResult r = null;
			Assert.DoesNotThrow(() => r = NeuMatExSessionPersist.Run(job));
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("decoder_id"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	// t9 loop 37 / both: a project load replaces the in-process extract registry, so fingerprints from the
	// previous project cannot carry over.
	[Test]
	public void ProjectLoad_ClearsRegistryFromPreviousProject() {
		string dir = TempProjectDir();
		try {
			NeuMatExExtractRegistry.Register(Fp("previous-project"));
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindFolderAfterLoad(dir, false);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(NeuMatExExtractRegistry.Count, Is.EqualTo(0));
		} finally {
			NeuMatExExtractRegistry.ClearAll();
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void NoProject_SessionOnly_NoSilentDump() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(new NeuMatExSessionPersistJob {
			ProjectOpen = false
		});
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeSessionOnly));
		Assert.That(r.WrittenPath, Is.Empty);
	}

	[Test]
	public void AppDataBackup_FailsClosed() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(new NeuMatExSessionPersistJob {
			WriteAppDataBackup = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("AppData"));
	}

	[Test]
	public void StreamingAssetsBackup_FailsClosed() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(new NeuMatExSessionPersistJob {
			WriteStreamingAssetsBackup = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("StreamingAssets"));
	}

	[Test]
	public void SaveMgrBusy_FailsClosed() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(new NeuMatExSessionPersistJob {
			SaveMgrBusy = true
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("busy"));
	}

	[Test]
	public void BindAfterLoad_MissingJson_FailsClosed() {
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.BindAfterLoad(
			Path.Combine(Path.GetTempPath(), "neumatex-missing-" + Path.GetRandomFileName() + ".json"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("session-only"));
	}

	[Test]
	public void ProjectFolder_WritesMeshFileHash8_NoColonInName() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-persist-" + Path.GetRandomFileName());
		Directory.CreateDirectory(dir);
		try {
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.Run(new NeuMatExSessionPersistJob {
				ProjectOpen = true,
				ProjectNeuMatExFolder = dir,
				MeshFileName = "Hero Mesh.fbx",
				DecoderIdSha256 = "sha256:abcdef0123456789aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
				PackageJson = "{\"ok\":true}"
			});
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.PersistMode, Is.EqualTo(NeuMatExSessionPersist.ModeProjectNeuMatEx));
			Assert.That(Path.GetFileName(r.WrittenPath), Is.EqualTo("Hero_Mesh.fbx_abcdef01.json"));
			Assert.That(Path.GetFileName(r.WrittenPath), Does.Not.Contain(":"));
			Assert.That(File.Exists(r.WrittenPath), Is.True);
			Assert.That(NeuMatExSessionPersist.BindAfterLoad(r.WrittenPath).Ok, Is.True);
		} finally {
			if (Directory.Exists(dir))
				Directory.Delete(dir, true);
		}
	}
}
