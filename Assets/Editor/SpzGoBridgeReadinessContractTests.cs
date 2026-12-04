using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {

	/// <summary>
	/// spz-go-multi-dcc Phase 2/3: a stub host (ZBrush / Painter) must stay honestly not-ready until its
	/// file-exchange bridge is actually installed, and then light up without a code change. These cover
	/// the readiness probe + install-marker contract; the live-DCC round-trip is a separate litmus.
	/// </summary>
	public sealed class SpzGoBridgeReadinessContractTests {
		string _tmpRoot;
		System.Func<string, bool> _savedProbe;

		[SetUp]
		public void SetUp() {
			_savedProbe = SpzGoHosts.BridgeInstalledProbe;
			_tmpRoot = Path.Combine(Path.GetTempPath(), "spz_go_bridge_test_" + System.Guid.NewGuid().ToString("N"));
			SpzGoBridgeInstall.InstallRootOverride = _tmpRoot;
			SpzGoHosts.BridgeInstalledProbe = SpzGoBridgeInstall.IsInstalled;
		}

		[TearDown]
		public void TearDown() {
			SpzGoHosts.BridgeInstalledProbe = _savedProbe;
			SpzGoBridgeInstall.InstallRootOverride = null;
			try { if (Directory.Exists(_tmpRoot)) Directory.Delete(_tmpRoot, true); } catch { }
		}

		[Test]
		public void Blender_IsAlwaysReady_WithoutAnyMarker() {
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.BlenderId), Is.True,
				"the Blender bridge ships working — no install marker required");
		}

		[Test]
		public void StubHosts_StartNotReady() {
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.False);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.False);
		}

		[Test]
		public void InstallMarker_FlipsReadinessOnlyWhilePluginPresent() {
			string pluginDir = Path.Combine(_tmpRoot, "installed_zbrush");
			Directory.CreateDirectory(pluginDir);
			File.WriteAllText(Path.Combine(pluginDir, "spz_zbrush_bridge.py"), "# stub");

			Assert.That(SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.ZBrushId, pluginDir), Is.True);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.True,
				"a recorded, present install must read as ready");
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.False,
				"installing ZBrush must not light Painter");

			// Deleting the entry script but leaving the folder must drop readiness. Directory.Exists
			// alone kept the logo lit after the user removed the bridge.
			File.Delete(Path.Combine(pluginDir, "spz_zbrush_bridge.py"));
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.False,
				"an empty install folder is not a bridge");

			File.WriteAllText(Path.Combine(pluginDir, "spz_zbrush_bridge.py"), "# stub");
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.True);

			Directory.Delete(pluginDir, true);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.False,
				"marker without the plugin file is not ready");
		}

		[Test]
		public void EmptyMarkerPath_IsNotInstalled() {
			Directory.CreateDirectory(_tmpRoot);
			File.WriteAllText(Path.Combine(_tmpRoot, SpzGoHosts.ZBrushId + ".installed"), "   ");
			Assert.That(SpzGoBridgeInstall.IsInstalled(SpzGoHosts.ZBrushId), Is.False,
				"a marker with no path must not light the logo");
		}

		[Test]
		public void ClearInstalled_TakesTheHostBackToNotReady() {
			// Painter layout: python/modules/SpzGo (bridge) + python/startup (autoload hook).
			string pyRoot = Path.Combine(_tmpRoot, "python");
			string pluginDir = Path.Combine(pyRoot, "modules", "SpzGo");
			Directory.CreateDirectory(pluginDir);
			Directory.CreateDirectory(Path.Combine(pyRoot, "startup"));
			File.WriteAllText(Path.Combine(pluginDir, "spz_painter_bridge.py"), "# stub");
			File.WriteAllText(Path.Combine(pyRoot, "startup", "spz_go_autoload.py"), "# stub");
			SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.PainterId, pluginDir);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.True);

			SpzGoBridgeInstall.ClearInstalled(SpzGoHosts.PainterId);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.False);
		}

		[Test]
		public void PainterMarker_WithoutStartupHook_IsNotReady() {
			// Folder marker: the bridge is present but python/startup/spz_go_autoload.py was deleted.
			string pyRoot = Path.Combine(_tmpRoot, "python_nohook");
			string pluginDir = Path.Combine(pyRoot, "modules", "SpzGo");
			Directory.CreateDirectory(pluginDir);
			File.WriteAllText(Path.Combine(pluginDir, "spz_painter_bridge.py"), "# stub");
			SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.PainterId, pluginDir);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.False,
				"no startup hook means Painter never loads the bridge, so the logo must stay off");
		}

		[Test]
		public void PainterMarker_PointingAtFile_ChecksStartupHookToo() {
			// Older marker that records the bridge file instead of its folder.
			string pyRoot = Path.Combine(_tmpRoot, "python_filemarker");
			string pluginDir = Path.Combine(pyRoot, "modules", "SpzGo");
			string entry = Path.Combine(pluginDir, "spz_painter_bridge.py");
			Directory.CreateDirectory(pluginDir);
			File.WriteAllText(entry, "# stub");
			SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.PainterId, entry);
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.False,
				"file-marker path must also require the startup hook");

			Directory.CreateDirectory(Path.Combine(pyRoot, "startup"));
			File.WriteAllText(Path.Combine(pyRoot, "startup", "spz_go_autoload.py"), "# stub");
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.PainterId), Is.True);
		}

		[Test]
		public void CopyInstall_DoesNotClaimSuccessWhenTheMarkerCannotBeWritten() {
			string shipDir = Path.Combine(_tmpRoot, "ship");
			string destDir = Path.Combine(_tmpRoot, "dest");
			Directory.CreateDirectory(shipDir);
			File.WriteAllText(Path.Combine(shipDir, "spz_zbrush_bridge.py"), "# stub");

			// Readiness is read back from the marker, so a copy whose marker never lands is not an
			// install. Point the marker root at a path blocked by a file so writing it fails.
			string blocker = Path.Combine(_tmpRoot, "blocker");
			File.WriteAllText(blocker, "not a directory");
			SpzGoBridgeInstall.InstallRootOverride = Path.Combine(blocker, "markers");

			bool ok = FastPath_API.TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.ZBrushId, shipDir, destDir, new[] { "spz_zbrush_bridge.py" }, "SpzGoBridge",
				out string message);

			Assert.That(ok, Is.False, "an install the UI cannot read back must not report success");
			Assert.That(message, Does.Contain("marker"), "the failure has to say what actually broke");
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.False,
				"reported state and effective readiness must agree");
		}

		[Test]
		public void CopyInstall_LeavesThePreviousBridgeWhenALaterShipFileIsMissing() {
			string shipDir = Path.Combine(_tmpRoot, "ship_partial");
			string destParent = Path.Combine(_tmpRoot, "dest_partial");
			string live = Path.Combine(destParent, "SpzGoBridge");
			Directory.CreateDirectory(shipDir);
			Directory.CreateDirectory(live);
			File.WriteAllText(Path.Combine(shipDir, "spz_zbrush_bridge.py"), "new-bridge");
			File.WriteAllText(Path.Combine(live, "spz_zbrush_bridge.py"), "old-bridge");
			File.WriteAllText(Path.Combine(live, "spz_http.py"), "old-http");

			bool ok = FastPath_API.TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.ZBrushId, shipDir, destParent,
				new[] { "spz_zbrush_bridge.py", "spz_http.py" }, "SpzGoBridge",
				out string message);

			Assert.That(ok, Is.False);
			Assert.That(message, Does.Contain("missing ship file"));
			Assert.That(File.ReadAllText(Path.Combine(live, "spz_zbrush_bridge.py")), Is.EqualTo("old-bridge"),
				"a missing later ship file must not overwrite the bridge already installed");
			Assert.That(File.ReadAllText(Path.Combine(live, "spz_http.py")), Is.EqualTo("old-http"));
			Assert.That(File.Exists(Path.Combine(live, "spz_zbrush_bridge.py.spz_new")), Is.False);
		}

		[Test]
		public void ZBrushCopy_LeavesTheInstalledBridgeWhenTheAutoloadShipFileIsMissing() {
			string shipDir = Path.Combine(_tmpRoot, "zb_ship_no_autoload");
			string dataRoot = Path.Combine(_tmpRoot, "ZBrushData2026");
			string live = Path.Combine(dataRoot, "ZStartup", "Python", "SpzGo");
			Directory.CreateDirectory(shipDir);
			Directory.CreateDirectory(live);
			File.WriteAllText(Path.Combine(shipDir, "spz_zbrush_bridge.py"), "new-bridge");
			File.WriteAllText(Path.Combine(shipDir, "spz_http.py"), "new-http");
			File.WriteAllText(Path.Combine(live, "spz_zbrush_bridge.py"), "old-bridge");
			File.WriteAllText(Path.Combine(live, "spz_http.py"), "old-http");

			bool ok = FastPath_API.TryCopyZBrushBridgeFiles(shipDir, dataRoot, out string message);

			Assert.That(ok, Is.False);
			Assert.That(message, Does.Contain("missing ship file spz_go_autoload.py"));
			Assert.That(File.ReadAllText(Path.Combine(live, "spz_zbrush_bridge.py")), Is.EqualTo("old-bridge"),
				"a missing startup script must not replace the bridge already installed");
			Assert.That(File.ReadAllText(Path.Combine(live, "spz_http.py")), Is.EqualTo("old-http"));
			Assert.That(Directory.Exists(Path.Combine(dataRoot, "ZStartup", "Python", "SpzGoAutoload")), Is.False);
		}

		[Test]
		public void ZBrushDataFolder_BeatsAnUnrelatedFolderThatMerelySaysZBrush() {
			string root = Path.Combine(_tmpRoot, "docs");
			string real = Path.Combine(root, "ZBrushData2026");
			string scratch = Path.Combine(root, "ZBrush Projects");
			Directory.CreateDirectory(real);
			Directory.CreateDirectory(scratch);
			// Make the scratch folder the most recently touched, which is what a working artist's
			// machine looks like — the real data folder is written rarely.
			Directory.SetLastWriteTimeUtc(real, new System.DateTime(2020, 1, 1));
			Directory.SetLastWriteTimeUtc(scratch, System.DateTime.UtcNow);

			Assert.That(FastPath_API.PickZBrushDataDir(new[] { root }), Is.EqualTo(real),
				"the folder ZBrush actually creates must win over any recently touched 'zbrush' folder");
		}

		[Test]
		public void ZBrushData_HigherYearBeatsNewerButOlderYearFolder() {
			string root = Path.Combine(_tmpRoot, "docs_years");
			string y2025 = Path.Combine(root, "ZBrushData2025");
			string y2026 = Path.Combine(root, "ZBrushData2026");
			Directory.CreateDirectory(y2025);
			Directory.CreateDirectory(y2026);
			Directory.SetLastWriteTimeUtc(y2025, System.DateTime.UtcNow);
			Directory.SetLastWriteTimeUtc(y2026, new System.DateTime(2020, 1, 1));
			Assert.That(FastPath_API.PickZBrushDataDir(new[] { root }), Is.EqualTo(y2026),
				"install into the newest ZBrush year, not whichever data folder was touched last");
			Assert.That(FastPath_API.ParseZBrushDataYear(y2026), Is.EqualTo(2026));
		}

		[Test]
		public void MaxonZBrushAssetFolder_BeatsAScratchFolder() {
			string maxon = Path.Combine(_tmpRoot, "Roaming", "Maxon");
			string hash = Path.Combine(maxon, "ZBrush_25_899B9208");
			string scratchRoot = Path.Combine(_tmpRoot, "docs_scratch");
			string scratch = Path.Combine(scratchRoot, "ZBrush Projects");
			Directory.CreateDirectory(hash);
			Directory.CreateDirectory(scratch);
			Directory.SetLastWriteTimeUtc(hash, new System.DateTime(2020, 1, 1));
			Directory.SetLastWriteTimeUtc(scratch, System.DateTime.UtcNow);
			Assert.That(FastPath_API.PickZBrushDataDir(new[] { maxon, scratchRoot }), Is.EqualTo(hash),
				"a Maxon ZBrush user-asset folder outranks a scratch folder that merely says zbrush");
		}

		[Test]
		public void ZBrushDataFolder_BeatsMaxonHashFolder() {
			string docs = Path.Combine(_tmpRoot, "public_docs");
			string data = Path.Combine(docs, "ZBrushData2026");
			string maxon = Path.Combine(_tmpRoot, "Maxon");
			string hash = Path.Combine(maxon, "ZBrush_25_HASH");
			Directory.CreateDirectory(data);
			Directory.CreateDirectory(hash);
			Assert.That(FastPath_API.PickZBrushDataDir(new[] { docs, maxon }), Is.EqualTo(data));
		}

		[Test]
		public void MergeZBrushPluginPath_ReplacesOnlyOurAutoloadEntry() {
			string merged = FastPath_API.MergeZBrushPluginPath(
				@"C:\OtherPlugins;C:\Users\Public\Documents\ZBrushData2025\ZStartup\Python\SpzGoAutoload",
				@"C:\Users\Public\Documents\ZBrushData2026\ZStartup\Python\SpzGoAutoload");
			Assert.That(merged, Does.Contain(@"C:\OtherPlugins"));
			Assert.That(merged, Does.Not.Contain("ZBrushData2025"));
			Assert.That(merged, Does.EndWith(@"ZBrushData2026\ZStartup\Python\SpzGoAutoload"));
		}

		[Test]
		public void WithNoZBrushDataFolder_AZBrushishFolderIsStillBetterThanNothing() {
			string root = Path.Combine(_tmpRoot, "docs2");
			string scratch = Path.Combine(root, "zbrush_stuff");
			Directory.CreateDirectory(scratch);
			Assert.That(FastPath_API.PickZBrushDataDir(new[] { root }), Is.EqualTo(scratch));
			Assert.That(FastPath_API.PickZBrushDataDir(new[] { Path.Combine(_tmpRoot, "missing") }), Is.Empty);
		}

		[Test]
		public void PainterLocator_DoesNotInventAFolderWhenPainterIsMissing() {
			string emptyDocs = Path.Combine(_tmpRoot, "empty_docs");
			Directory.CreateDirectory(emptyDocs);
			var loc = PainterInstallLocator.Resolve(new PainterInstallInfo[0], "", new[] { emptyDocs },
				new PainterDiskFileSystem());
			Assert.That(loc.PythonRoot, Is.Empty, "must not invent a user folder when Painter is not installed");
			Assert.That(loc.InstallDir, Is.Empty);
		}

		[Test]
		public void PainterLocator_PicksHighestVersionAmongExistingTrees() {
			string docs = Path.Combine(_tmpRoot, "painter_docs");
			string legacy = Path.Combine(docs, "Adobe", "Adobe Substance 3D Painter");
			string v10 = Path.Combine(docs, "Adobe", "Adobe Substance 3D Painter 10.1");
			Directory.CreateDirectory(legacy);
			Directory.CreateDirectory(v10);

			var loc = PainterInstallLocator.Resolve(new PainterInstallInfo[0], "", new[] { docs },
				new PainterDiskFileSystem());
			Assert.That(loc.PythonRoot, Is.EqualTo(Path.Combine(v10, "python")),
				"versioned Painter user tree must beat an unversioned sibling");
			Assert.That(PainterInstallLocator.ParseFolderVersion(v10).Major, Is.EqualTo(10));
			Assert.That(PainterInstallLocator.ParseFolderVersion(v10).Minor, Is.EqualTo(1));
		}

		[Test]
		public void PainterLocator_FindsInstallOnAnyDriveAndCreatesTreeWhenNeverLaunched() {
			// Painter installed on a non-C: drive (registry InstallLocation) and never launched.
			string install = Path.Combine(_tmpRoot, "E_Tools", "Adobe Substance 3D Painter");
			string docs = Path.Combine(_tmpRoot, "OneDrive", "Documents");
			Directory.CreateDirectory(install);
			Directory.CreateDirectory(docs);
			var loc = PainterInstallLocator.Resolve(
				new[] { new PainterInstallInfo { DisplayName = "Adobe Substance 3D Painter", DisplayVersion = "12.2.0", InstallLocation = install } },
				"", new[] { docs }, new PainterDiskFileSystem());
			Assert.That(loc.InstallDir, Is.EqualTo(install));
			Assert.That(loc.Version, Is.EqualTo("12.2.0"));
			Assert.That(loc.TreeCreated, Is.True);
			Assert.That(loc.PythonRoot, Is.EqualTo(Path.Combine(docs, "Adobe", "Adobe Substance 3D Painter", "python")));
		}

		[Test]
		public void PainterLocator_PrefersPainterLogFolderOverDocumentsGuess() {
			string docs = Path.Combine(_tmpRoot, "redirected_docs");
			string logged = Path.Combine(_tmpRoot, "logged_user", "Adobe Substance 3D Painter", "python");
			Directory.CreateDirectory(Path.Combine(docs, "Adobe", "Adobe Substance 3D Painter"));
			Directory.CreateDirectory(logged);
			string log = "Plugins search path :['" + logged.Replace('\\', '/') + "', 'C:/Program Files/Adobe/x/resources/python']";
			var loc = PainterInstallLocator.Resolve(new PainterInstallInfo[0], log, new[] { docs },
				new PainterDiskFileSystem());
			Assert.That(loc.PythonRoot, Is.EqualTo(logged), "the folder Painter itself scans must win");
			Assert.That(loc.Source, Is.EqualTo("Painter log"));
		}

		[Test]
		public void BlenderExecutable_PicksHighestMajorMinorInPath() {
			string low = @"C:\Program Files\Blender Foundation\Blender 3.6\blender.exe";
			string high = @"C:\Program Files\Blender Foundation\Blender 4.2\blender.exe";
			Assert.That(FastPath_API.PickBlenderExecutable(new[] { low, high }), Is.EqualTo(high));
			Assert.That(FastPath_API.ParseBlenderVersionFromPath(high), Is.EqualTo((4, 2)));
			Assert.That(FastPath_API.ParseBlenderVersionFromPath(low), Is.EqualTo((3, 6)));
		}

		[Test]
		public void UnsetProbe_LeavesStubsNotReady() {
			SpzGoHosts.BridgeInstalledProbe = null;
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.ZBrushId), Is.False,
				"headless / no-probe must never claim a stub is ready");
			Assert.That(SpzGoHosts.IsBridgeReady(SpzGoHosts.BlenderId), Is.True);
		}
	}
}
