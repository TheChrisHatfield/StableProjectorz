using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {

	/// <summary>
	/// spz-go-multi-dcc R15: every host section shows the same controls, but the values behind them are
	/// that host's own. These cover the storage half of that contract — the panel half lives in the
	/// section builder tests.
	/// </summary>
	public sealed class SpzGoHostPrefsContractTests {
		readonly Dictionary<string, int> _savedInts = new Dictionary<string, int>();
		readonly Dictionary<string, string> _savedStrings = new Dictionary<string, string>();
		readonly HashSet<string> _absent = new HashSet<string>();

		[SetUp]
		public void ClearHostPrefs() {
			foreach (var host in SpzGoHosts.All) {
				StashInt(SpzGoHostPrefs.AxisOrderKey(host.Id));
				StashInt(SpzGoHostPrefs.FlipKey(host.Id));
				StashInt(SpzGoHostPrefs.ModeKey(host.Id));
				StashInt(SpzGoHostPrefs.SettingsOpenKey(host.Id));
				StashString(SpzGoHostPrefs.ImportPathKey(host.Id));
				StashString(SpzGoHostPrefs.ExportPathKey(host.Id));
			}
			StashInt(ExportAxisSettings.AxisOrderPrefKey);
			StashInt(ExportAxisSettings.FlipXPrefKey);
			StashInt(ExportAxisSettings.FlipYPrefKey);
			StashInt(ExportAxisSettings.FlipZPrefKey);
		}

		[TearDown]
		public void RestoreHostPrefs() {
			foreach (var kv in _savedInts) PlayerPrefs.SetInt(kv.Key, kv.Value);
			foreach (var kv in _savedStrings) PlayerPrefs.SetString(kv.Key, kv.Value);
			foreach (string key in _absent) PlayerPrefs.DeleteKey(key);
			_savedInts.Clear();
			_savedStrings.Clear();
			_absent.Clear();
			PlayerPrefs.Save();
		}

		void StashInt(string key) {
			if (PlayerPrefs.HasKey(key)) _savedInts[key] = PlayerPrefs.GetInt(key);
			else _absent.Add(key);
			PlayerPrefs.DeleteKey(key);
		}

		void StashString(string key) {
			if (PlayerPrefs.HasKey(key)) _savedStrings[key] = PlayerPrefs.GetString(key);
			else _absent.Add(key);
			PlayerPrefs.DeleteKey(key);
		}

		[Test]
		public void DefaultImportMesh_ZBrushIsObj_OthersStayFbx() {
			Assert.That(SpzGoHosts.DefaultImportMeshFileName(SpzGoHosts.BlenderId), Is.EqualTo("from_blender.fbx"));
			Assert.That(SpzGoHosts.DefaultImportMeshFileName(SpzGoHosts.ZBrushId), Is.EqualTo("from_zbrush.obj"),
				"ZBrush pushes from_zbrush.obj; an .fbx default makes Settings look for a file that is never written");
			Assert.That(SpzGoHosts.DefaultImportMeshFileName(SpzGoHosts.PainterId), Is.EqualTo("from_painter.fbx"));
			Assert.That(SpzGoHosts.DefaultImportMeshFileName(null), Is.EqualTo("from_blender.fbx"));
			string sections = System.IO.File.ReadAllText(System.IO.Path.GetFullPath(
				"Assets/_gm/Features/AddonSystem/AddonUI_MGR.SpzGoSections.cs"));
			Assert.That(sections, Does.Contain("SpzGoHosts.DefaultImportMeshFileName(hostId)"),
				"host exchange defaults must use the host's push filename");
			Assert.That(sections, Does.Not.Contain("from_\" + hostId + \".fbx\""));
		}

		[Test]
		public void Registry_CoversTheThreeSpecifiedHostsWithDistinctKeys() {
			Assert.That(SpzGoHosts.Get(SpzGoHosts.BlenderId), Is.Not.Null);
			Assert.That(SpzGoHosts.Get(SpzGoHosts.ZBrushId), Is.Not.Null);
			Assert.That(SpzGoHosts.Get(SpzGoHosts.PainterId), Is.Not.Null);

			var ids = new HashSet<string>();
			foreach (var host in SpzGoHosts.All) {
				Assert.That(ids.Add(host.Id), Is.True, "duplicate host id " + host.Id);
				Assert.That(host.DisplayName, Is.Not.Null.And.Not.Empty);
				// A section whose icon fails to resolve must still render a header (R: host header).
				Assert.That(host.Glyph, Is.Not.Null.And.Not.Empty, host.Id + " needs a placeholder glyph");
			}
		}

		[Test]
		public void StubbedHosts_CarryAReasonInsteadOfSilentFailure() {
			foreach (var host in SpzGoHosts.All) {
				if (host.BridgeReady) continue;
				Assert.That(host.NotReadyReason, Is.Not.Null.And.Not.Empty,
					host.Id + " must say why activate cannot run");
			}
			Assert.That(SpzGoHosts.Blender.BridgeReady, Is.True, "the Blender bridge ships working");
		}

		[Test]
		public void MandatorySet_IsTheSameShapeForEveryHost() {
			// The list is shared by construction; assert it still names the controls the spec requires,
			// so dropping one from the template is a test failure rather than a missing row in the panel.
			CollectionAssert.Contains(SpzGoHostSection.MandatorySettingsLabels, ExportAxisSettings.AxisOrderLabel);
			CollectionAssert.Contains(SpzGoHostSection.MandatorySettingsLabels, ExportAxisSettings.FlipLabel);
			CollectionAssert.Contains(SpzGoHostSection.MandatorySettingsLabels, SpzGoHostSection.AutofillLabel);
			CollectionAssert.Contains(SpzGoHostSection.MandatorySettingsLabels, SpzGoHostSection.ImportPathLabel);
			CollectionAssert.Contains(SpzGoHostSection.MandatorySettingsLabels, SpzGoHostSection.ExportPathLabel);
		}

		[Test]
		public void WidgetNames_AreHostQualifiedSoSectionsDoNotCollide() {
			var names = new HashSet<string>();
			foreach (var host in SpzGoHosts.All) {
				Assert.That(names.Add(SpzGoHostSection.SectionName(host.Id)), Is.True);
				Assert.That(names.Add(SpzGoHostSection.LogoName(host.Id)), Is.True);
				Assert.That(names.Add(SpzGoHostSection.ModeToggleName(host.Id, SpzGoMode.Import)), Is.True);
				Assert.That(names.Add(SpzGoHostSection.ModeToggleName(host.Id, SpzGoMode.Export)), Is.True);
			}
		}

		[Test]
		public void AxisAndFlip_AreStoredPerHost() {
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.BlenderId, (int)ExportAxisSettings.AxisOrder.ZXY);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.BlenderId, 2);

			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.ZBrushId), Is.EqualTo(0),
				"ZBrush must not inherit Blender's axis order");
			Assert.That(SpzGoHostPrefs.GetFlipIndex(SpzGoHosts.ZBrushId), Is.EqualTo(0),
				"ZBrush must not inherit Blender's flip");

			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.ZBrushId, (int)ExportAxisSettings.AxisOrder.YXZ);
			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.BlenderId),
				Is.EqualTo((int)ExportAxisSettings.AxisOrder.ZXY),
				"writing ZBrush must not disturb Blender");
		}

		[Test]
		public void Mode_DefaultsToExportAndRoundTripsPerHost() {
			foreach (var host in SpzGoHosts.All)
				Assert.That(SpzGoHostPrefs.GetMode(host.Id), Is.EqualTo(SpzGoMode.Export), host.Id);

			SpzGoHostPrefs.SetMode(SpzGoHosts.PainterId, SpzGoMode.Import);
			Assert.That(SpzGoHostPrefs.GetMode(SpzGoHosts.PainterId), Is.EqualTo(SpzGoMode.Import));
			Assert.That(SpzGoHostPrefs.GetMode(SpzGoHosts.BlenderId), Is.EqualTo(SpzGoMode.Export),
				"one host switching direction must not move another");
		}

		[Test]
		public void SettingsDropTab_DefaultsCollapsedPerHost() {
			foreach (var host in SpzGoHosts.All)
				Assert.That(SpzGoHostPrefs.GetSettingsOpen(host.Id), Is.False, host.Id);

			SpzGoHostPrefs.SetSettingsOpen(SpzGoHosts.ZBrushId, true);
			Assert.That(SpzGoHostPrefs.GetSettingsOpen(SpzGoHosts.ZBrushId), Is.True);
			Assert.That(SpzGoHostPrefs.GetSettingsOpen(SpzGoHosts.BlenderId), Is.False,
				"opening one drop-tab must not open another (R5)");
		}

		[Test]
		public void CoerceToDataDir_DropsPathsFromAnotherProject() {
			string live = @"C:\session\StableProjectorzGO_session";
			string watched = live + @"\StableProjectorzGO_exchange\from_spz.fbx";
			string stale = @"D:\DRIVE_DOWNLOADS\76_DEMO_Data\StableProjectorzGO_exchange\from_spz.fbx";

			Assert.That(SpzGoHostPrefs.CoerceToDataDir(stale, watched, live), Is.EqualTo(watched),
				"a path from another project is invisible to the DCC watcher on the live data_dir");
			Assert.That(SpzGoHostPrefs.CoerceToDataDir(@"E:\exports\hero.fbx", watched, live),
				Is.EqualTo(@"E:\exports\hero.fbx"),
				"an explicit path outside the project is not an exchange leftover");
			Assert.That(SpzGoHostPrefs.CoerceToDataDir("", watched, live), Is.EqualTo(watched));
			Assert.That(SpzGoHostPrefs.CoerceToDataDir(null, watched, live), Is.EqualTo(watched));
			string custom = live + @"\StableProjectorzGO_exchange\custom.fbx";
			Assert.That(SpzGoHostPrefs.CoerceToDataDir(custom, watched, live), Is.EqualTo(custom),
				"a path already inside the live data_dir stays");
			string sibling = @"C:\session\StableProjectorzGO_session_other\from_spz.fbx";
			Assert.That(SpzGoHostPrefs.IsPathUnderDirectory(sibling, live), Is.False,
				"a directory that only shares a prefix is not the live data_dir");
			Assert.That(SpzGoHostPrefs.CoerceToDataDir(stale, watched, null), Is.EqualTo(stale),
				"without a live data_dir there is nothing to retarget to");

			string runner = System.IO.File.ReadAllText(System.IO.Path.GetFullPath(
				"Assets/_gm/Features/AddonSystem/AddonUI_MGR.cs"));
			Assert.That(runner, Does.Contain("SpzGoHostPrefs.CoerceToDataDir"),
				"headless Import/Export must retarget before writing, or a stale field still misses Blender");
		}

		[Test]
		public void Paths_AreStoredPerHostAndDirection() {
			SpzGoHostPrefs.SetPath(SpzGoHosts.BlenderId, import: true, value: "A");
			SpzGoHostPrefs.SetPath(SpzGoHosts.BlenderId, import: false, value: "B");
			SpzGoHostPrefs.SetPath(SpzGoHosts.PainterId, import: true, value: "C");

			Assert.That(SpzGoHostPrefs.GetPath(SpzGoHosts.BlenderId, true), Is.EqualTo("A"));
			Assert.That(SpzGoHostPrefs.GetPath(SpzGoHosts.BlenderId, false), Is.EqualTo("B"));
			Assert.That(SpzGoHostPrefs.GetPath(SpzGoHosts.PainterId, true), Is.EqualTo("C"));
			Assert.That(SpzGoHostPrefs.GetPath(SpzGoHosts.PainterId, false), Is.EqualTo(""));
		}

		[Test]
		public void HostBasis_MatchesTheSharedBasisForEverySelection() {
			for (int order = 0; order < ExportAxisSettings.AxisOrderNames.Length; order++) {
				for (int flip = 0; flip < ExportAxisSettings.FlipNames.Length; flip++) {
					SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.ZBrushId, order);
					SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.ZBrushId, flip);

					ExportAxisSettings.SetAxisOrderIndex(order);
					ExportAxisSettings.SetFlipIndex(flip);

					var hostBasis = SpzGoHostPrefs.GetExportBasis(SpzGoHosts.ZBrushId);
					var shared = ExportAxisSettings.Snapshot();
					Assert.That(hostBasis.Order, Is.EqualTo(shared.Order), $"order {order} flip {flip}");
					Assert.That(hostBasis.FlipX, Is.EqualTo(shared.FlipX), $"order {order} flip {flip}");
					Assert.That(hostBasis.FlipY, Is.EqualTo(shared.FlipY), $"order {order} flip {flip}");
					Assert.That(hostBasis.FlipZ, Is.EqualTo(shared.FlipZ), $"order {order} flip {flip}");
				}
			}
		}

		[Test]
		public void ActivatingAHost_PushesItsOwnBasisIntoTheExportPipeline() {
			// The writers snapshot the shared basis, so a host transfer that skipped this step would
			// silently reuse whichever host ran last.
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.ZBrushId, (int)ExportAxisSettings.AxisOrder.XZY);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.ZBrushId, 1);
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.PainterId, (int)ExportAxisSettings.AxisOrder.YZX);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.PainterId, 3);

			SpzGoHostPrefs.ApplyExportBasisToShared(SpzGoHosts.ZBrushId);
			Assert.That(ExportAxisSettings.Snapshot().Order, Is.EqualTo(ExportAxisSettings.AxisOrder.XZY));
			Assert.That(ExportAxisSettings.FlipIndex, Is.EqualTo(1));

			SpzGoHostPrefs.ApplyExportBasisToShared(SpzGoHosts.PainterId);
			Assert.That(ExportAxisSettings.Snapshot().Order, Is.EqualTo(ExportAxisSettings.AxisOrder.YZX));
			Assert.That(ExportAxisSettings.FlipIndex, Is.EqualTo(3));

			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.ZBrushId),
				Is.EqualTo((int)ExportAxisSettings.AxisOrder.XZY),
				"pushing Painter's basis must not rewrite ZBrush's stored one");
		}

		[Test]
		public void ActivatingBlender_PushesDefaultBasisSoRoundTripStaysIdentity() {
			// Regression guard for the reported "geometry offset after Blender <-> SPZ" bug:
			// import from Blender deliberately skips the stored axis basis
			// (ShouldApplyExportAxisBasisOnImport), so the export side must not apply one either.
			// A stored non-default Blender basis (e.g. Flip X migrated from the legacy shared keys)
			// otherwise mirrored the mesh on every SPZ->Blender export with no inverse on return,
			// permanently displacing round-tripped geometry.
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.BlenderId, (int)ExportAxisSettings.AxisOrder.XZY);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.BlenderId, 1); // "X" — value seen in live player prefs
			try {
				SpzGoHostPrefs.ApplyExportBasisToShared(SpzGoHosts.BlenderId);
				var pushed = ExportAxisSettings.Snapshot();
				Assert.That(pushed.IsDefault, Is.True,
					"Blender transfers must use the fixed -Z/Y convention, not the stored pref");
				Assert.That(pushed.MapOutput(new Vector3(1f, 2f, 3f)), Is.EqualTo(new Vector3(1f, 2f, 3f)),
					"the pushed Blender basis must be the identity map on outgoing geometry");

				Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.BlenderId),
					Is.EqualTo((int)ExportAxisSettings.AxisOrder.XZY),
					"the stored pref stays untouched — only the transfer path ignores it");
				Assert.That(SpzGoHostPrefs.GetFlipIndex(SpzGoHosts.BlenderId), Is.EqualTo(1));
			} finally {
				SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.BlenderId, 0);
				SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.BlenderId, 0);
				ExportAxisSettings.SetAxisOrderIndex(0);
				ExportAxisSettings.SetFlipIndex(0);
			}
		}

		[Test]
		public void ExchangePath_ResolvesHostIdAndAppliesThatBasisOnDccExport() {
			// Logo Export already called ApplyExportBasisToShared; DCC HTTP only had a path — without
			// path/host resolution a ZBrush pull would reuse Blender's last shared basis.
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.BlenderId, (int)ExportAxisSettings.AxisOrder.XYZ);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.BlenderId, 0);
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.ZBrushId, (int)ExportAxisSettings.AxisOrder.YZX);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.ZBrushId, 4);
			SpzGoHostPrefs.ApplyExportBasisToShared(SpzGoHosts.BlenderId);

			string zbPath = System.IO.Path.Combine(
				"C:", "tmp", "StableProjectorzGO_exchange", SpzGoHosts.ZBrushId, "from_spz.fbx");
			Assert.That(SpzGoHostPrefs.TryResolveHostIdFromExchangePath(zbPath),
				Is.EqualTo(SpzGoHosts.ZBrushId));
			Assert.That(SpzGoHostPrefs.TryApplyExportBasisForPath(zbPath, null), Is.True);
			Assert.That(ExportAxisSettings.Snapshot().Order, Is.EqualTo(ExportAxisSettings.AxisOrder.YZX));
			Assert.That(ExportAxisSettings.FlipIndex, Is.EqualTo(4));

			string flatBlender = System.IO.Path.Combine(
				"C:", "tmp", "StableProjectorzGO_exchange", "from_spz.fbx");
			Assert.That(SpzGoHostPrefs.TryResolveHostIdFromExchangePath(flatBlender),
				Is.EqualTo(SpzGoHosts.BlenderId));

			string unknownFolder = System.IO.Path.Combine(
				"C:", "tmp", "StableProjectorzGO_exchange", "typo", "from_spz.fbx");
			Assert.That(SpzGoHostPrefs.TryResolveHostIdFromExchangePath(unknownFolder), Is.Null,
				"an unknown exchange folder must not be treated as Blender");

			string dottedFolder = System.IO.Path.Combine(
				"C:", "tmp", "StableProjectorzGO_exchange", "v1.0", "from_spz.fbx");
			Assert.That(SpzGoHostPrefs.TryResolveHostIdFromExchangePath(dottedFolder), Is.Null,
				"a folder whose name contains a dot is not the flat Blender file");
			Assert.That(SpzGoHostPrefs.TryApplyExportBasisForPath(unknownFolder, null), Is.False);
			Assert.That(ExportAxisSettings.Snapshot().Order, Is.EqualTo(ExportAxisSettings.AxisOrder.YZX),
				"refusing an unknown folder must leave the shared basis alone");

			string exchangeDirOnly = System.IO.Path.Combine("C:", "tmp", "StableProjectorzGO_exchange");
			Assert.That(SpzGoHostPrefs.TryResolveHostIdFromExchangePath(exchangeDirOnly), Is.Null,
				"the exchange root alone does not name a host");

			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.PainterId, (int)ExportAxisSettings.AxisOrder.ZYX);
			Assert.That(SpzGoHostPrefs.TryApplyExportBasisForPath(@"D:\elsewhere\custom.fbx", SpzGoHosts.PainterId),
				Is.True);
			Assert.That(ExportAxisSettings.Snapshot().Order, Is.EqualTo(ExportAxisSettings.AxisOrder.ZYX));
			Assert.That(SpzGoHostPrefs.TryApplyExportBasisForPath(@"D:\elsewhere\custom.fbx", null), Is.False);
		}

		[Test]
		public void FastPathImportFromFile_WiresHostBasisBeforeAssimp() {
			string src = System.IO.File.ReadAllText(
				System.IO.Path.GetFullPath("Assets/_gm/Features/AddonSystem/FastPath_API.cs"));
			int idx = src.IndexOf("public bool Import3DModelFromFile", System.StringComparison.Ordinal);
			Assert.That(idx, Is.GreaterThanOrEqualTo(0));
			string body = src.Substring(idx, System.Math.Min(2200, src.Length - idx));
			int apply = body.IndexOf("TryApplyExportBasisForPath", System.StringComparison.Ordinal);
			int load = body.IndexOf("TryImportModelFromFile", System.StringComparison.Ordinal);
			Assert.That(apply, Is.GreaterThanOrEqualTo(0));
			Assert.That(load, Is.GreaterThan(apply), "basis must be set before Assimp snapshots it");
			string http = System.IO.File.ReadAllText(
				System.IO.Path.GetFullPath("Assets/_gm/Features/AddonSystem/Addon_HttpServer.cs"));
			int mesh = http.IndexOf("spz.cmd.import_3d_model", System.StringComparison.Ordinal);
			Assert.That(mesh, Is.GreaterThanOrEqualTo(0));
			Assert.That(http.Substring(mesh, System.Math.Min(400, http.Length - mesh)), Does.Contain("host_id"));
			Assert.That(http.Substring(mesh, System.Math.Min(800, http.Length - mesh)), Does.Contain("albedo_filepath"));
			string sock = System.IO.File.ReadAllText(
				System.IO.Path.GetFullPath("Assets/_gm/Features/AddonSystem/Addon_SocketServer.cs"));
			int rpc = sock.IndexOf("case \"spz.cmd.import_3d_model\":", System.StringComparison.Ordinal);
			Assert.That(rpc, Is.GreaterThanOrEqualTo(0));
			// The case label first appears in the long-running-command switch; anchor on the handler
			// call so the window can't stop inside that list before the albedo read.
			int handler = sock.IndexOf("Import3DModelFromFile(imPath", rpc, System.StringComparison.Ordinal);
			Assert.That(handler, Is.GreaterThanOrEqualTo(0), "the RPC handler must forward the import to the fast path");
			Assert.That(sock.Substring(rpc, handler - rpc), Does.Contain("albedo_filepath"));
			Assert.That(body, Does.Contain("SetPendingExchangeAlbedo"));
			int resetPending = body.IndexOf("SetPendingExchangeAlbedo(null)", System.StringComparison.Ordinal);
			Assert.That(resetPending, Is.GreaterThanOrEqualTo(0));
			Assert.That(resetPending, Is.LessThan(load),
				"a previous handshake PNG must be cleared before this mesh import starts");
			Assert.That(body, Does.Contain("ShouldApplyExportAxisBasisOnImport"),
				"Blender-authored FBX must not be remapped by the GO axis pref");
			Assert.That(body, Does.Contain("TryImportModelFromFile(absolutePath, applyExportAxisBasis)"),
				"the blender opt-out must reach Assimp, not stop at a comment");
		}

		[Test]
		public void BlenderHostImport_DoesNotApplyGoAxisBasis() {
			Assert.That(SpzGoHostPrefs.ShouldApplyExportAxisBasisOnImport(SpzGoHosts.BlenderId), Is.False);
			Assert.That(SpzGoHostPrefs.ShouldApplyExportAxisBasisOnImport(SpzGoHosts.ZBrushId), Is.True);
			Assert.That(SpzGoHostPrefs.ShouldApplyExportAxisBasisOnImport(null), Is.True);
		}

		[Test]
		public void FastPathExportToPath_WiresHostBasisApplyBeforeSave() {
			string src = System.IO.File.ReadAllText(
				System.IO.Path.GetFullPath("Assets/_gm/Features/AddonSystem/FastPath_API.cs"));
			int idx = src.IndexOf("public bool Export3DWithTexturesToPath", System.StringComparison.Ordinal);
			Assert.That(idx, Is.GreaterThanOrEqualTo(0));
			string body = src.Substring(idx, System.Math.Min(1800, src.Length - idx));
			Assert.That(body, Does.Contain("TryApplyExportBasisForPath"),
				"DCC export must push host axis prefs before Save_MGR writes the mesh");
			Assert.That(body, Does.Contain("hostId"),
				"optional hostId from HTTP/TCP must reach the basis apply");
		}

		[Test]
		public void Blender_AdoptsTheAxisSettingUsersAlreadyHad() {
			ExportAxisSettings.SetAxisOrderIndex((int)ExportAxisSettings.AxisOrder.ZYX);
			ExportAxisSettings.SetFlipIndex(2);

			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.BlenderId),
				Is.EqualTo((int)ExportAxisSettings.AxisOrder.ZYX));
			Assert.That(SpzGoHostPrefs.GetFlipIndex(SpzGoHosts.BlenderId), Is.EqualTo(2));
			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.ZBrushId), Is.EqualTo(0),
				"only Blender wrote the pre-host keys");
		}

		[Test]
		public void Migration_DoesNotOverwriteAnExplicitHostChoice() {
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.BlenderId, (int)ExportAxisSettings.AxisOrder.YXZ);
			ExportAxisSettings.SetAxisOrderIndex((int)ExportAxisSettings.AxisOrder.ZYX);

			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.BlenderId),
				Is.EqualTo((int)ExportAxisSettings.AxisOrder.YXZ));
		}

		[Test]
		public void OutOfRangeSelections_Clamp() {
			SpzGoHostPrefs.SetAxisOrderIndex(SpzGoHosts.ZBrushId, 999);
			SpzGoHostPrefs.SetFlipIndex(SpzGoHosts.ZBrushId, -4);
			Assert.That(SpzGoHostPrefs.GetAxisOrderIndex(SpzGoHosts.ZBrushId),
				Is.EqualTo(ExportAxisSettings.AxisOrderNames.Length - 1));
			Assert.That(SpzGoHostPrefs.GetFlipIndex(SpzGoHosts.ZBrushId), Is.EqualTo(0));
		}

		[Test]
		public void WidgetsResolveTheirHostByWalkingUpToTheSection() {
			var panel = new GameObject("AddonPanel_StableProjectorzGO_SPZ GO");
			try {
				var section = new GameObject(SpzGoHostSection.SectionName(SpzGoHosts.ZBrushId));
				section.transform.SetParent(panel.transform, false);
				var settings = new GameObject("SectionContent_Settings");
				settings.transform.SetParent(section.transform, false);
				var dropdown = new GameObject("Dropdown_" + ExportAxisSettings.AxisOrderLabel);
				dropdown.transform.SetParent(settings.transform, false);

				Assert.That(SpzGoHostSection.HostIdForWidget(dropdown.transform),
					Is.EqualTo(SpzGoHosts.ZBrushId),
					"a settings widget must resolve to its own host, not the first section in the panel");
				Assert.That(SpzGoHostSection.HostIdForWidget(panel.transform), Is.Null,
					"a widget outside every section has no host scope");
			} finally {
				Object.DestroyImmediate(panel);
			}
		}
	}
}
