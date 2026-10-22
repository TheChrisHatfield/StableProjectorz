"""Contract: ZBrush + Substance Painter file-exchange bridges share the SPZ protocol, stay importable
in plain CPython (DCC APIs guarded), keep host-namespaced exchange folders, and are wired to SPZ-side
installers that flip readiness (spz-go-multi-dcc Phase 2/3).

These are protocol/wiring contracts. The live-DCC mesh round-trip is a separate litmus that needs the
DCC installed, so it is intentionally not asserted here (no false success).
"""
import importlib.util
import os
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
EXT = ROOT / "External"
SHIP = ROOT / "Assets" / "StreamingAssets" / "Addons" / "StableProjectorzGO"
FASTPATH_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "FastPath_API.cs"
SECTIONS_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "AddonUI_MGR.SpzGoSections.cs"
HOSTS_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "SpzGoHosts.cs"
INSTALL_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "SpzGoBridgeInstall.cs"
UIMGR_CS = ROOT / "Assets" / "_gm" / "Features" / "AddonSystem" / "AddonUI_MGR.cs"

PULL_MARKER = "spz_go_pull_request.json"


def _load(path: Path, name: str):
    spec = importlib.util.spec_from_file_location(name, str(path))
    mod = importlib.util.module_from_spec(spec)
    # Bridges do `import spz_http` when not a package — make the sibling importable.
    sys.path.insert(0, str(path.parent))
    try:
        spec.loader.exec_module(mod)
    finally:
        sys.path.pop(0)
    return mod


class ZBrushPainterBridgeContractTests(unittest.TestCase):
    def test_external_and_ship_copies_synced(self):
        for sub, files in (
            ("ZBrushBridge", ("spz_zbrush_bridge.py", "spz_http.py", "spz_go_autoload.py", "install_into_zbrush.py")),
            ("PainterBridge", ("spz_painter_plugin.py", "spz_http.py", "install_into_painter.py")),
        ):
            ext_dir = EXT / ("ZBrush_SpzBridge" if sub == "ZBrushBridge" else "Painter_SpzBridge")
            for f in files:
                ext_f = ext_dir / f
                ship_f = SHIP / sub / f
                self.assertTrue(ext_f.is_file(), f"missing External file {ext_f}")
                self.assertTrue(ship_f.is_file(), f"missing ship file {ship_f}")
                self.assertEqual(ext_f.read_bytes(), ship_f.read_bytes(),
                                 f"{sub}/{f} ship copy must match External source")

    def test_zbrush_bridge_imports_and_protocol(self):
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge")
        self.assertEqual(z.HOST_ID, "zbrush")
        self.assertEqual(z.PULL_REQUEST_NAME, PULL_MARKER)
        self.assertEqual(z.EXCHANGE_SUBDIR, "zbrush")
        self.assertTrue(z.push_mesh_path("X").endswith(os.path.join("X", "from_zbrush.obj")))
        self.assertTrue(z.spz_pull_fbx("X").endswith(os.path.join("X", "from_spz.fbx")))
        # DCC op must be guarded (no live ZBrush here) and must not raise.
        ok, _ = z._zbrush_export_active_tool("X")
        self.assertFalse(ok)
        for fn in ("spz_import", "spz_export", "spz_poll_pull_request", "create_palette"):
            self.assertTrue(callable(getattr(z, fn)))
        # Palette registration must no-op (return False) outside ZBrush.
        self.assertFalse(z.create_palette())

    def test_zbrush_palette_registers_once_per_session(self):
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_palette_once")
        calls = []

        class _Z:
            def add_subpalette(self, path, *_a, **_k):
                calls.append(("sub", path))

            def add_button(self, path, *_a, **_k):
                calls.append(("btn", path))

        z._palettes_settled.clear()
        z._zbc = lambda: _Z()
        self.assertTrue(z.create_palette())
        self.assertTrue(z.create_palette())
        subs = [path for kind, path in calls if kind == "sub"]
        buttons = [path for kind, path in calls if kind == "btn"]
        self.assertEqual(subs, ["Tool:SPZ GO", "ZPlugin:SPZ GO"])
        self.assertEqual(len(buttons), 6)
        self.assertTrue(any(p.startswith("Tool:SPZ GO:") for p in buttons))
        self.assertTrue(any(p.startswith("ZPlugin:SPZ GO:") for p in buttons))

    def test_zbrush_palette_retries_a_rejected_menu_without_stacking_the_other(self):
        """add_subpalette/add_button return False when ZBrush did not create the item.

        A Tool refusal must stay retryable. The ZPlugin that did land must not gain a second
        row of buttons when the user Loads the script again.
        """
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_palette_retry")
        calls = []
        state = {"tool": False}

        class _Z:
            def add_subpalette(self, path, *_a, **_k):
                calls.append(("sub", path))
                if path.startswith("Tool"):
                    return state["tool"]
                return True

            def add_button(self, path, *_a, **_k):
                calls.append(("btn", path))
                return True

        z._palettes_settled.clear()
        z._zbc = lambda: _Z()
        self.assertTrue(z.create_palette())
        self.assertEqual([p for k, p in calls if k == "sub"], ["Tool:SPZ GO", "ZPlugin:SPZ GO"])
        self.assertEqual(len([p for k, p in calls if k == "btn"]), 3)
        self.assertTrue(all(p.startswith("ZPlugin:SPZ GO:") for k, p in calls if k == "btn"))

        calls.clear()
        self.assertTrue(z.create_palette())
        self.assertEqual(calls, [("sub", "Tool:SPZ GO")])

        state["tool"] = True
        calls.clear()
        self.assertTrue(z.create_palette())
        self.assertEqual([p for k, p in calls if k == "sub"], ["Tool:SPZ GO"])
        self.assertEqual(len([p for k, p in calls if k == "btn"]), 3)
        self.assertTrue(all(p.startswith("Tool:SPZ GO:") for k, p in calls if k == "btn"))

        calls.clear()
        self.assertTrue(z.create_palette())
        self.assertEqual(calls, [])

    def test_zbrush_palette_false_from_both_menus_stays_retryable(self):
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_palette_both_false")
        calls = []

        class _Z:
            def add_subpalette(self, path, *_a, **_k):
                calls.append(path)
                return False

            def add_button(self, path, *_a, **_k):
                calls.append(("btn", path))
                return True

        z._palettes_settled.clear()
        z._zbc = lambda: _Z()
        self.assertFalse(z.create_palette())
        self.assertEqual(calls, ["Tool:SPZ GO", "ZPlugin:SPZ GO"])
        calls.clear()
        self.assertFalse(z.create_palette())
        self.assertEqual(calls, ["Tool:SPZ GO", "ZPlugin:SPZ GO"])

    def test_zbrush_palette_incomplete_button_is_not_registered_again(self):
        """A button that returns False may already sit under a created subpalette.

        Loading again must not call add_button for that menu, or the buttons that did land stack.
        """
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_palette_incomplete")
        calls = []

        class _Z:
            def add_subpalette(self, path, *_a, **_k):
                calls.append(("sub", path))
                return True

            def add_button(self, path, *_a, **_k):
                calls.append(("btn", path))
                return False

        z._palettes_settled.clear()
        z._zbc = lambda: _Z()
        self.assertTrue(z.create_palette())
        self.assertEqual(len([p for k, p in calls if k == "btn"]), 2)
        calls.clear()
        self.assertTrue(z.create_palette())
        self.assertEqual(calls, [])

    def test_zbrush_palette_button_exception_does_not_stack_on_reload(self):
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_palette_throw")
        calls = []

        class _Z:
            def add_subpalette(self, path, *_a, **_k):
                calls.append(("sub", path))
                return True

            def add_button(self, path, *_a, **_k):
                calls.append(("btn", path))
                if "Export to SPZ" in path:
                    raise RuntimeError("boom")
                return True

        z._palettes_settled.clear()
        z._zbc = lambda: _Z()
        self.assertTrue(z.create_palette())
        first = list(calls)
        self.assertEqual(len([p for k, p in first if k == "sub"]), 2)
        calls.clear()
        self.assertTrue(z.create_palette())
        self.assertEqual(calls, [], "a throw after the subpalette exists must not register that menu again")

    def test_zbrush_bridge_uses_confirmed_2026_python_api(self):
        # Spike result: ZBrush 2026 ships `zbrush.commands` (stubs at
        # Documentation/python-api/stubs/zbrush/commands.pyi). Pin the confirmed calls so the mesh ops
        # can't silently regress back to guessed entry points (export_tool / run_zscript / IPress).
        src = (EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py").read_text(encoding="utf-8")
        self.assertIn("import zbrush.commands", src)
        self.assertIn("set_next_filename", src)
        self.assertIn('press("Tool:Export")', src)
        self.assertIn('press("Tool:Import")', src)
        self.assertIn("add_subpalette", src)
        self.assertIn("add_button", src)
        self.assertIn("Tool:SPZ GO", src)
        self.assertIn("ZPlugin:SPZ GO", src)
        # Old guesswork must be gone.
        self.assertNotIn("run_zscript", src)
        self.assertNotIn("export_tool", src)
        self.assertNotIn("IPress,Tool:Export", src)

    def test_painter_first_sight_keeps_a_stamp_written_after_start(self):
        import time
        p = _load(EXT / "Painter_SpzBridge" / "spz_painter_plugin.py", "spz_painter_plugin_seed")
        started = time.time()
        with tempfile.TemporaryDirectory() as td:
            stamp = os.path.join(td, "from_spz.spz_go_ready")
            with open(stamp, "w", encoding="utf-8") as handle:
                handle.write("spz_go_ready=1\n")
            os.utime(stamp, (started - 60, started - 60))
            self.assertTrue(p._first_sight_is_leftover(stamp, (1, 1), started))
            os.utime(stamp, (started + 2, started + 2))
            self.assertFalse(p._first_sight_is_leftover(stamp, (1, 1), started),
                             "a stamp written after Painter opened is this session's export")
            self.assertTrue(p._first_sight_is_leftover(stamp, None, started))
            req = os.path.join(td, p.PULL_REQUEST_NAME)
            with open(req, "w", encoding="utf-8") as handle:
                handle.write("{}\n")
            os.utime(req, (started - 60, started - 60))
            p._drop_pull_if_leftover(td, started)
            self.assertFalse(os.path.isfile(req))
            with open(req, "w", encoding="utf-8") as handle:
                handle.write("{}\n")
            os.utime(req, (started + 2, started + 2))
            p._drop_pull_if_leftover(td, started)
            self.assertTrue(os.path.isfile(req))
        src = (EXT / "Painter_SpzBridge" / "spz_painter_plugin.py").read_text(encoding="utf-8")
        tick = src.find("def _watch_tick")
        body = src[tick:src.find("def start_plugin", tick)]
        self.assertIn("_first_sight_is_leftover", body)
        self.assertIn("_plugin_started_at = time.time()", src)
        # A marker written after start must survive the first poll; only an older one is dropped.
        self.assertIn("_drop_pull_if_leftover(exdir, _plugin_started_at)", src)
        self.assertIn("_first_sight_is_leftover(stamp, fp, switched_from)", body)
        self.assertIn("_bound_exchange_dir = \"\"", src)

    def test_painter_bridge_imports_and_protocol(self):
        p = _load(EXT / "Painter_SpzBridge" / "spz_painter_plugin.py", "spz_painter_plugin")
        self.assertEqual(p.HOST_ID, "painter")
        self.assertEqual(p.PULL_REQUEST_NAME, PULL_MARKER)
        self.assertEqual(p.EXCHANGE_SUBDIR, "painter")
        self.assertEqual(p.PACK_LABEL_MAP["basecolor"], "albedo")
        self.assertEqual(p.PACK_LABEL_MAP["roughness"], "roughness")
        # Plugin lifecycle exists and start/close are safe without Painter/Qt.
        self.assertTrue(callable(p.start_plugin))
        self.assertTrue(callable(p.close_plugin))
        p.start_plugin()
        p.close_plugin()
        # Export must refuse without UVs / Painter (no false success).
        ok, _ = p._painter_export_textures_and_mesh("X")
        self.assertFalse(ok)

    def test_zbrush_import_refuses_a_missing_mesh(self):
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_import")
        ok, msg = z._zbrush_import_mesh("")
        self.assertFalse(ok)
        self.assertIn("missing", msg)

    def test_zbrush_export_wait_rejects_an_unchanged_file(self):
        import tempfile
        import time
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_wait")
        with tempfile.TemporaryDirectory() as td:
            path = os.path.join(td, "from_zbrush.obj")
            with open(path, "w", encoding="utf-8") as f:
                f.write("stale")
            before = z._stat_sig(path)
            self.assertFalse(z.wait_for_exported_file(path, before, tries=2, delay_s=0))
            time.sleep(0.02)
            with open(path, "w", encoding="utf-8") as f:
                f.write("fresh-mesh-bytes")
            self.assertTrue(z.wait_for_exported_file(path, before, tries=2, delay_s=0))
            missing = os.path.join(td, "absent.obj")
            self.assertFalse(z.wait_for_exported_file(missing, None, tries=2, delay_s=0))

    def test_zbrush_pull_keeps_marker_until_export_succeeds(self):
        import tempfile
        z = _load(EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py", "spz_zbrush_bridge_pull")
        with tempfile.TemporaryDirectory() as td:
            req = os.path.join(td, PULL_MARKER)
            with open(req, "w", encoding="utf-8") as f:
                f.write('{"host":"zbrush"}')
            z.resolve_exchange_dir = lambda url=None: (td, "")
            z.spz_export = lambda: (False, "no tool")
            ok, _msg = z.spz_poll_pull_request()
            self.assertFalse(ok)
            self.assertTrue(os.path.isfile(req), "failed ZBrush export must leave the marker")
            z.spz_export = lambda: (True, "ok")
            ok, _msg = z.spz_poll_pull_request()
            self.assertTrue(ok)
            self.assertFalse(os.path.isfile(req), "successful ZBrush export must clear the marker")
            with open(req, "w", encoding="utf-8") as f:
                f.write('{"host":"painter"}')
            z.spz_export = lambda: (_ for _ in ()).throw(AssertionError("foreign host"))
            ok, msg = z.spz_poll_pull_request()
            self.assertFalse(ok)
            self.assertIn("different host", msg)
            self.assertTrue(os.path.isfile(req))

    def test_painter_pull_keeps_marker_when_export_fails(self):
        # Delete-before-push burned every SPZ Import on the first watcher tick while Painter export
        # still fails closed (spike). Keep the marker on failure; only clear it after a successful push.
        import tempfile
        p = _load(EXT / "Painter_SpzBridge" / "spz_painter_plugin.py", "spz_painter_plugin_pull")
        with tempfile.TemporaryDirectory() as td:
            req = os.path.join(td, PULL_MARKER)
            with open(req, "w", encoding="utf-8") as f:
                f.write('{"host":"painter"}')
            p.spz_export = lambda: (False, "spike not ready")  # type: ignore
            self.assertFalse(p._consume_pull_request(td))
            self.assertTrue(os.path.isfile(req), "failed push must leave the marker for a later retry")
            # Same fingerprint must not re-spam every poll.
            self.assertFalse(p._consume_pull_request(td))
            p.spz_export = lambda: (True, "ok")  # type: ignore
            # Touch the request so the debounce sees a fresh Import click.
            with open(req, "w", encoding="utf-8") as f:
                f.write('{"host":"painter","retry":1}')
            self.assertTrue(p._consume_pull_request(td))
            self.assertFalse(os.path.isfile(req), "successful push must clear the marker")
            with open(req, "w", encoding="utf-8") as f:
                f.write('{"host":"zbrush"}')
            p.spz_export = lambda: (_ for _ in ()).throw(AssertionError("foreign host"))
            self.assertFalse(p._consume_pull_request(td))
            self.assertTrue(os.path.isfile(req), "a marker for another host must stay")
            src = (EXT / "Painter_SpzBridge" / "spz_painter_plugin.py").read_text(encoding="utf-8")
            start = src.split("def start_plugin", 1)[1].split("def close_plugin", 1)[0]
            self.assertLess(start.find("close_plugin()"), start.find("_timer = QtCore.QTimer"),
                            "reload must stop the previous watcher before starting another")

    def test_export_http_passes_host_id_for_axis_basis(self):
        # Without host_id, Unity reused whichever host last applied the shared ExportAxisSettings.
        for sub, host in (
            ("ZBrush_SpzBridge/spz_http.py", "zbrush"),
            ("Painter_SpzBridge/spz_http.py", "painter"),
            ("Blender_SpzBridge/spz_http.py", "blender"),
        ):
            src = (EXT / sub).read_text(encoding="utf-8")
            self.assertIn('body["host_id"]', src, sub)
            self.assertIn("host_id: Optional[str]", src, sub)
        zb = (EXT / "ZBrush_SpzBridge" / "spz_zbrush_bridge.py").read_text(encoding="utf-8")
        self.assertIn("host_id=HOST_ID", zb)
        pn = (EXT / "Painter_SpzBridge" / "spz_painter_plugin.py").read_text(encoding="utf-8")
        self.assertIn("host_id=HOST_ID", pn)
        bl = (EXT / "Blender_SpzBridge" / "__init__.py").read_text(encoding="utf-8")
        self.assertIn('host_id="blender"', bl)
        for sub in (
            "ZBrush_SpzBridge/spz_http.py",
            "Painter_SpzBridge/spz_http.py",
            "Blender_SpzBridge/spz_http.py",
        ):
            src = (EXT / sub).read_text(encoding="utf-8")
            imp = src.split("def post_import_3d_model", 1)[1].split("def post_export_3d_to_path", 1)[0]
            self.assertIn('body["host_id"]', imp, sub + " import")
        self.assertIn("post_import_3d_model(url, out, host_id=HOST_ID)", zb)
        self.assertIn("post_import_3d_model(url, out, host_id=HOST_ID)", pn)

    def test_painter_open_closes_before_create_when_reload_missing(self):
        src = (EXT / "Painter_SpzBridge" / "spz_painter_plugin.py").read_text(encoding="utf-8")
        body = src.split("def _painter_open_project_from_mesh")[1].split("def _painter_export")[0]
        self.assertIn("reload_mesh", body)
        self.assertIn('getattr(project, "close"', body)
        self.assertIn("already has a project open", body)

    def test_installers_target_user_dirs_not_program_files(self):
        for name in ("ZBrush_SpzBridge/install_into_zbrush.py", "Painter_SpzBridge/install_into_painter.py"):
            src = (EXT / name).read_text(encoding="utf-8")
            # Resolve into the user profile / Documents, never construct a Program Files target.
            self.assertIn("expanduser", src)
            self.assertNotIn('join("C:', src)
            self.assertNotIn('"Program Files"', src)  # no literal used as a path segment
            self.assertIn("SPZ_GO_INSTALL_OK", src)
            self.assertIn("SPZ_GO_INSTALL_FAIL", src)

    def test_install_keeps_previous_files_when_a_ship_file_is_missing(self):
        zb = _load(EXT / "ZBrush_SpzBridge" / "install_into_zbrush.py", "zb_install_partial")
        pn = _load(EXT / "Painter_SpzBridge" / "install_into_painter.py", "pn_install_partial")
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            zsrc = root / "zsrc"
            zsrc.mkdir()
            (zsrc / "spz_zbrush_bridge.py").write_text("new-bridge", encoding="utf-8")
            live = root / "zscripts" / "ZStartup" / "Python" / "SpzGo"
            live.mkdir(parents=True)
            (live / "spz_zbrush_bridge.py").write_text("old-bridge", encoding="utf-8")
            (live / "spz_http.py").write_text("old-http", encoding="utf-8")
            (live / "user_note.txt").write_text("keep", encoding="utf-8")
            self.assertEqual(zb.main(["--src", str(zsrc), "--dest", str(root / "zscripts"), "--no-startup"]), 1)
            self.assertEqual((live / "spz_zbrush_bridge.py").read_text(encoding="utf-8"), "old-bridge")
            self.assertEqual((live / "spz_http.py").read_text(encoding="utf-8"), "old-http")
            self.assertEqual((live / "user_note.txt").read_text(encoding="utf-8"), "keep")

            psrc = root / "psrc"
            psrc.mkdir()
            (psrc / "spz_painter_plugin.py").write_text("new-painter", encoding="utf-8")
            pdest = root / "plugins"
            pdest.mkdir()
            (pdest / "spz_painter_plugin.py").write_text("old-painter", encoding="utf-8")
            (pdest / "spz_http.py").write_text("old-http", encoding="utf-8")
            (pdest / "other_plugin.py").write_text("other", encoding="utf-8")
            self.assertEqual(pn.main(["--src", str(psrc), "--dest", str(pdest)]), 1)
            self.assertEqual((pdest / "spz_painter_plugin.py").read_text(encoding="utf-8"), "old-painter")
            self.assertEqual((pdest / "other_plugin.py").read_text(encoding="utf-8"), "other")
            self.assertFalse((pdest / "spz_painter_plugin.py.spz_new").exists())

    def test_zbrush_install_puts_only_the_autoload_on_the_startup_folder(self):
        zb = _load(EXT / "ZBrush_SpzBridge" / "install_into_zbrush.py", "zb_install_layout")
        merged = zb.merge_plugin_path(
            r"C:\OtherPlugins;C:\Users\Public\Documents\ZBrushData2025\ZStartup\Python\SpzGoAutoload",
            r"C:\Users\Public\Documents\ZBrushData2026\ZStartup\Python\SpzGoAutoload",
        )
        self.assertIn(r"C:\OtherPlugins", merged)
        self.assertNotIn("ZBrushData2025", merged)
        self.assertTrue(merged.endswith(r"ZBrushData2026\ZStartup\Python\SpzGoAutoload"))
        with tempfile.TemporaryDirectory() as td:
            dest = Path(td) / "ZBrushData2026"
            code = zb.main([
                "--src", str(EXT / "ZBrush_SpzBridge"),
                "--dest", str(dest),
                "--no-startup",
            ])
            self.assertEqual(code, 0)
            module = dest / "ZStartup" / "Python" / "SpzGo"
            auto = dest / "ZStartup" / "Python" / "SpzGoAutoload"
            self.assertTrue((module / "spz_zbrush_bridge.py").is_file())
            self.assertTrue((module / "spz_http.py").is_file())
            self.assertFalse((module / "spz_go_autoload.py").is_file())
            py = [p.name for p in auto.glob("*.py")]
            self.assertEqual(py, ["spz_go_autoload.py"])

    def test_zbrush_resolver_targets_confirmed_public_zbrushdata(self):
        # Spike result: ZBrush 2026 user data lives under Public Documents (ZBrushData2026), not the
        # personal Documents folder. Both resolvers must look there.
        py = (EXT / "ZBrush_SpzBridge" / "install_into_zbrush.py").read_text(encoding="utf-8")
        self.assertIn("PUBLIC", py)
        self.assertIn("zbrushdata", py.lower())
        cs = FASTPATH_CS.read_text(encoding="utf-8")
        body = cs.split("FindZBrushUserScriptsDir")[1].split("catch")[0]
        self.assertIn("PUBLIC", body)
        self.assertIn("ZBrushData", body)

    def test_painter_resolver_does_not_invent_plugins_dir(self):
        py = (EXT / "Painter_SpzBridge" / "install_into_painter.py").read_text(encoding="utf-8")
        self.assertIn("pick_painter_plugins_dir", py)
        self.assertIn('return ""', py)
        cs = FASTPATH_CS.read_text(encoding="utf-8")
        self.assertIn("PickPainterPluginsDir", cs)
        self.assertIn("ParsePainterVersionFromPath", cs)

    def test_host_install_resolvers_rank_by_version(self):
        # Blender: highest Blender X.Y in the path. ZBrush: ZBrushData year. Painter: after "Painter".
        cs = FASTPATH_CS.read_text(encoding="utf-8")
        self.assertIn("PickBlenderExecutable", cs)
        self.assertIn("ParseBlenderVersionFromPath", cs)
        self.assertIn("ParseZBrushDataYear", cs)
        zb = (EXT / "ZBrush_SpzBridge" / "install_into_zbrush.py").read_text(encoding="utf-8")
        self.assertIn(r"zbrushdata(\d{4})", zb)
        self.assertIn("year", zb)
        self.assertIn("SpzGoAutoload", zb)
        self.assertIn("ZBRUSH_PLUGIN_PATH", zb)
        self.assertNotIn("GoZApps", zb)
        pn = (EXT / "Painter_SpzBridge" / "install_into_painter.py").read_text(encoding="utf-8")
        self.assertIn(r"Painter\s+(\d+", pn)

    def test_spz_side_installers_and_readiness_wired(self):
        fp = FASTPATH_CS.read_text(encoding="utf-8")
        self.assertIn("TryInstallSpzGoZBrushBridge", fp)
        self.assertIn("TryCopyZBrushBridgeFiles", fp)
        start = fp.index("public static string ReadUserEnvironmentRaw")
        register = fp[start:fp.index("public static int ParseZBrushDataYear", start)]
        self.assertIn("DoNotExpandEnvironmentNames", register)
        self.assertNotIn("GetEnvironmentVariable", register)
        self.assertIn("ExpandString", register)
        self.assertIn("SpzGoEnvBroadcast", register)
        self.assertIn("TryRegisterZBrushPluginAutoload", fp)
        self.assertIn("ZBRUSH_PLUGIN_PATH", fp)
        self.assertIn("SpzGoAutoload", fp)
        self.assertIn("TryInstallSpzGoPainterBridge", fp)
        self.assertIn("FindZBrushUserScriptsDir", fp)
        self.assertIn("FindPainterPluginsDir", fp)
        self.assertIn("SpzGoBridgeInstall.MarkInstalled", fp)
        # Never elevate: no Program Files target in the resolvers.
        self.assertNotIn("ProgramFiles", fp.split("FindZBrushUserScriptsDir")[1].split("}")[0])

        hosts = HOSTS_CS.read_text(encoding="utf-8")
        self.assertIn("BridgeInstalledProbe", hosts)
        self.assertIn("public static bool IsBridgeReady", hosts)

        install = INSTALL_CS.read_text(encoding="utf-8")
        self.assertIn("MarkInstalled", install)
        self.assertIn("IsInstalled", install)

        ui = UIMGR_CS.read_text(encoding="utf-8")
        self.assertIn("SpzGoHosts.BridgeInstalledProbe = SpzGoBridgeInstall.IsInstalled", ui)
        self.assertIn("do_install_zbrush_bridge", ui)
        self.assertIn("do_install_painter_bridge", ui)

        sections = SECTIONS_CS.read_text(encoding="utf-8")
        self.assertIn("Install into ZBrush", sections)
        self.assertIn("Install into Substance Painter", sections)
        self.assertIn("SpzGoHosts.IsBridgeReady", sections)


if __name__ == "__main__":
    unittest.main()
