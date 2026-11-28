"""
Headless harness for the SPZ GO Substance Painter bridge.

Run:  python External/Painter_SpzBridge/tests/test_bridge_painter.py

Painter's `substance_painter` package only exists inside Painter, so this file installs a stub
package that records calls. It covers the bridge logic (export config, preset attributes, pull
request lifecycle, stale stamps) and the installer (ZBrush-style two-folder layout + legacy cleanup).
The live check against real Painter 12.2 is a separate step (see the Painter README).
"""

from __future__ import annotations

import json
import os
import shutil
import sys
import tempfile
import time
import types

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
SHIP = os.path.join(REPO, "Assets", "StreamingAssets", "Addons", "StableProjectorzGO", "PainterBridge")
sys.path.insert(0, SHIP)

FAILS = []


def check(name, cond, detail=""):
    print(("PASS " if cond else "FAIL ") + name + (("  -- " + str(detail)) if (detail and not cond) else ""))
    if not cond:
        FAILS.append(name)


# --- substance_painter stub ---------------------------------------------------------------------

class _Calls:
    create = []
    reload = []
    textures = []
    open = True
    busy = False


class _Preset:
    def __init__(self, name, url):
        self.name = name      # plain attribute, like the real PredefinedExportPreset
        self.url = url


class _TexSet:
    def __init__(self, name):
        self._n = name

    @property
    def name(self):          # property, like the real TextureSet
        return self._n


class _Status:
    def __init__(self, text):
        self._t = text

    def __str__(self):
        return self._t


def _install_stub():
    sp = types.ModuleType("substance_painter")
    export = types.ModuleType("substance_painter.export")
    project = types.ModuleType("substance_painter.project")
    textureset = types.ModuleType("substance_painter.textureset")
    ui = types.ModuleType("substance_painter.ui")

    class MeshExportOption:
        TriangulatedMesh = "TriangulatedMesh"

    class Settings:
        pass

    class MeshReloadingSettings:
        pass

    class ReloadMeshStatus:
        SUCCESS = _Status("ReloadMeshStatus.SUCCESS")

    def export_mesh(path, option):
        with open(path, "wb") as f:
            f.write(b"F" * 200)
        return types.SimpleNamespace(status=_Status("ExportStatus.Success"), message="ok")

    def list_predefined_export_presets():
        return [_Preset("Generic", "generic.spexp"),
                _Preset("PBR Metallic Roughness", "pbr.spexp")]

    def export_project_textures(config):
        _Calls.textures.append(config)
        os.makedirs(config["exportPath"], exist_ok=True)
        return types.SimpleNamespace(status=_Status("ExportStatus.Success"), message="ok",
                                     textures={("ts", "x"): ["a.png", "b.png"]})

    def is_busy():
        return _Calls.busy

    def is_open():
        return _Calls.open

    def create(mesh_file_path, settings=None):
        _Calls.create.append(mesh_file_path)
        _Calls.open = True

    def reload_mesh(path, settings, cb):
        _Calls.reload.append(path)
        cb(ReloadMeshStatus.SUCCESS)

    export.MeshExportOption = MeshExportOption
    export.export_mesh = export_mesh
    export.list_predefined_export_presets = list_predefined_export_presets
    export.export_project_textures = export_project_textures
    project.Settings = Settings
    project.MeshReloadingSettings = MeshReloadingSettings
    project.is_busy = is_busy
    project.is_open = is_open
    project.create = create
    project.reload_mesh = reload_mesh
    textureset.all_texture_sets = lambda: [_TexSet("Main"), _TexSet("Arm")]
    ui.add_menu = lambda menu: None
    sp.export, sp.project, sp.textureset, sp.ui = export, project, textureset, ui
    sys.modules.update({
        "substance_painter": sp,
        "substance_painter.export": export,
        "substance_painter.project": project,
        "substance_painter.textureset": textureset,
        "substance_painter.ui": ui,
    })


_install_stub()
import spz_http  # noqa: E402
import spz_painter_bridge as B  # noqa: E402
import install_into_painter as I  # noqa: E402


def _drain_until(pred, timeout=3.0):
    end = time.time() + timeout
    while time.time() < end:
        B._drain_http()
        if pred():
            return True
        time.sleep(0.02)
    B._drain_http()
    return pred()


# --- installer ----------------------------------------------------------------------------------

def test_installer():
    tmp = tempfile.mkdtemp(prefix="spz_painter_inst_")
    try:
        root = os.path.join(tmp, "python")
        os.makedirs(os.path.join(root, "plugins"))
        open(os.path.join(root, "plugins", "spz_painter_plugin.py"), "w").write("old")
        open(os.path.join(root, "plugins", "spz_http.py"), "w").write("old")
        mod, err = I.install(SHIP, root)
        check("installer: no error on shipped files", err == "", err)
        check("installer: modules/SpzGo/spz_painter_bridge.py written",
              os.path.isfile(os.path.join(root, "modules", "SpzGo", "spz_painter_bridge.py")))
        check("installer: modules/SpzGo/spz_http.py written",
              os.path.isfile(os.path.join(root, "modules", "SpzGo", "spz_http.py")))
        check("installer: startup/spz_go_autoload.py written",
              os.path.isfile(os.path.join(root, "startup", "spz_go_autoload.py")))
        check("installer: no bridge files left in plugins/",
              not os.path.exists(os.path.join(root, "plugins", "spz_painter_plugin.py"))
              and not os.path.exists(os.path.join(root, "plugins", "spz_http.py")))
        check("installer: no spz_http.py in startup/",
              not os.path.exists(os.path.join(root, "startup", "spz_http.py")))
        # Missing ship file: must fail before touching live files.
        broken = os.path.join(tmp, "broken")
        shutil.copytree(SHIP, broken)
        os.remove(os.path.join(broken, "spz_go_autoload.py"))
        live = os.path.join(root, "modules", "SpzGo", "spz_painter_bridge.py")
        before = open(live, "rb").read()
        _, err2 = I.install(broken, root)
        check("installer: missing ship file is reported", "spz_go_autoload.py" in err2, err2)
        check("installer: failed install leaves live bridge untouched",
              open(live, "rb").read() == before)
        # Re-install is idempotent.
        _, err3 = I.install(SHIP, root)
        check("installer: second install succeeds", err3 == "", err3)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def test_log_discovery_beats_documents():
    # Painter's log names the python folder it scans. That must win over a Documents tree.
    tmp = tempfile.mkdtemp(prefix="spz_painter_logdisc_")
    old_local = os.environ.get("LOCALAPPDATA")
    try:
        local = os.path.join(tmp, "Local")
        logged = os.path.join(tmp, "Redirected", "Adobe Substance 3D Painter", "python")
        os.makedirs(os.path.join(local, "Adobe", "Adobe Substance 3D Painter"))
        os.makedirs(logged)
        log = os.path.join(local, "Adobe", "Adobe Substance 3D Painter", "log.txt")
        with open(log, "w", encoding="utf-8") as f:
            f.write("old session line\n")
            f.write("Plugins search path :['C:/Users/x/Old/python', 'C:/Program Files/Adobe/resources/python']\n")
            f.write("Plugins search path :['%s', 'C:/Program Files/Adobe/resources/python']\n"
                    % logged.replace("\\", "/"))
        os.environ["LOCALAPPDATA"] = local
        got = I.find_painter_python_root()
        check("discovery: last session's log path wins", got == logged, got)
        check("discovery: resources folder is never chosen",
              "resources" not in I.painter_log_python_roots(log)[0].lower())
    finally:
        if old_local is None:
            os.environ.pop("LOCALAPPDATA", None)
        else:
            os.environ["LOCALAPPDATA"] = old_local
        shutil.rmtree(tmp, ignore_errors=True)


def test_version_parse():
    check("version: ignores 3 in 3D",
          I._parse_painter_version(r"C:\x\Adobe Substance 3D Painter 12.2") == (12, 2))
    check("version: unversioned tree is 0",
          I._parse_painter_version(r"C:\x\Adobe Substance 3D Painter") == (0,))


# --- bridge: presets and export -----------------------------------------------------------------

def test_pick_preset_uses_attributes():
    url, name = B._pick_preset(sys.modules["substance_painter.export"])
    check("preset: picks PBR metallic roughness", name == "PBR Metallic Roughness", name)
    check("preset: url is a plain string (not a callable)", url == "pbr.spexp", url)


def test_pick_preset_never_falls_back_to_2d_view():
    # Live run showed "2D View" first in the list with no PBR match: it exports one base-colour map.
    export = sys.modules["substance_painter.export"]
    orig = export.list_predefined_export_presets
    export.list_predefined_export_presets = lambda: [_Preset("2D View", "2d.spexp"),
                                                     _Preset("Unity (Metallic Standard)", "unity.spexp")]
    try:
        url, name = B._pick_preset(export)
        check("preset: 2D View is skipped when another preset exists", name.startswith("Unity"), name)
    finally:
        export.list_predefined_export_presets = orig


def test_texture_set_name_no_deprecation_call():
    # TextureSet.name is a str subclass that is also callable; calling it logs a deprecation warning.
    class _Callable(str):
        def __call__(self):
            raise AssertionError("must not call a str-valued name")
    class _Ts:
        name = _Callable("Main")
    check("names: str-valued callable name is read without calling it", B._name_of(_Ts()) == "Main")


def test_export_config():
    tmp = tempfile.mkdtemp(prefix="spz_painter_exp_")
    try:
        _Calls.textures.clear()
        mesh, summary = B._export_current_model(tmp)
        check("export: mesh written", os.path.isfile(mesh) and os.path.getsize(mesh) > B.MIN_FBX_BYTES)
        cfg = _Calls.textures[-1]
        check("export: exportPath is the exchange dir", cfg["exportPath"] == tmp)
        check("export: defaultExportPreset is a url string", cfg["defaultExportPreset"] == "pbr.spexp")
        check("export: one exportList entry per texture set", len(cfg.get("exportList", [])) == 2,
              cfg.get("exportList"))
        check("export: exportList uses rootPath with names", cfg["exportList"][0] == {"rootPath": "Main"})
        check("export: summary reports map count", "2 map" in summary, summary)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def test_open_or_reload_paths():
    _Calls.create.clear()
    _Calls.reload.clear()
    _Calls.open = False
    B._open_or_reload("C:/a/from_spz.fbx")
    check("open: no project -> create", _Calls.create == ["C:/a/from_spz.fbx"], _Calls.create)
    _Calls.open = True
    B._open_or_reload("C:/a/from_spz.fbx")
    check("open: project open -> reload_mesh (never close)", _Calls.reload == ["C:/a/from_spz.fbx"],
          _Calls.reload)
    _Calls.busy = True
    try:
        B._open_or_reload("C:/a/from_spz.fbx")
        check("open: busy Painter raises instead of queuing", False, "no raise")
    except RuntimeError:
        check("open: busy Painter raises instead of queuing", True)
    finally:
        _Calls.busy = False


# --- pull request lifecycle ---------------------------------------------------------------------

def test_stuck_busy_flag_expires():
    # A reload whose callback never arrives must not block the watcher forever.
    B._set_busy(True)
    B._busy_since = time.time() - (B.BUSY_TIMEOUT_S + 5)
    check("busy: stale flag expires after the timeout", B._is_busy() is False)
    B._set_busy(True)
    check("busy: fresh flag still blocks", B._is_busy() is True)
    B._set_busy(False)
    _Calls.busy = True
    check("busy: Painter's own is_busy() still blocks", B._is_busy() is True)
    _Calls.busy = False
    check("busy: idle when neither flag nor Painter is busy", B._is_busy() is False)


def test_pull_request_lifecycle():
    tmp = tempfile.mkdtemp(prefix="spz_painter_pull_")
    posted = []
    orig = spz_http.post_import_3d_model
    try:
        B._exdir = tmp
        req = os.path.join(tmp, B.PULL_REQUEST_NAME)
        with open(req, "w") as f:
            json.dump({"host": "painter"}, f)
        spz_http.post_import_3d_model = lambda url, path, host_id=None: (posted.append(path) or {"success": True})
        B._last_failed_pull_fp = None
        B._consume_pull_request(tmp)
        check("pull: marker removed after successful export", not os.path.exists(req))
        check("pull: export written before import call",
              _drain_until(lambda: len(posted) == 1))
        check("pull: import posted to from_painter.fbx",
              posted and posted[0].endswith("from_painter.fbx"), posted)

        # Failed export keeps the marker (so the user can retry) and does not spin.
        with open(req, "w") as f:
            json.dump({"host": "painter"}, f)
        B._busy = False
        old_export = B._export_current_model

        def boom(_):
            raise RuntimeError("simulated export failure")
        B._export_current_model = boom
        try:
            B._consume_pull_request(tmp)
            check("pull: failed export keeps marker", os.path.exists(req))
            fp_before = B._last_failed_pull_fp
            B._consume_pull_request(tmp)
            check("pull: failed marker not retried every tick", B._last_failed_pull_fp == fp_before)
        finally:
            B._export_current_model = old_export

        # A marker for another host is ignored.
        other = os.path.join(tmp, B.PULL_REQUEST_NAME)
        with open(other, "w") as f:
            json.dump({"host": "zbrush"}, f)
        B._last_failed_pull_fp = None
        n = len(posted)
        B._consume_pull_request(tmp)
        check("pull: other host's marker ignored", os.path.exists(other) and len(posted) == n)
    finally:
        spz_http.post_import_3d_model = orig
        B._exdir = None
        shutil.rmtree(tmp, ignore_errors=True)


def test_stale_stamp_is_not_reimported():
    tmp = tempfile.mkdtemp(prefix="spz_painter_stamp_")
    try:
        stamp = os.path.join(tmp, "from_spz" + B.READY_STAMP_SUFFIX)
        fbx = os.path.join(tmp, "from_spz.fbx")
        with open(fbx, "wb") as f:
            f.write(b"F" * 200)
        with open(stamp, "w") as f:
            f.write("old")
        old_t = time.time() - 3600
        os.utime(stamp, (old_t, old_t))
        B._exdir = tmp
        B._plugin_started_at = time.time()
        B._seeded = False
        B._last_ready_fp = None
        _Calls.reload.clear()
        _Calls.create.clear()
        B._watch_tick()
        check("stamp: leftover from before start is not opened",
              not _Calls.reload and not _Calls.create)
        # A fresh stamp after start is opened.
        time.sleep(0.01)
        with open(stamp, "w") as f:
            f.write("new")
        B._watch_tick()
        check("stamp: new stamp opens from_spz.fbx", bool(_Calls.reload or _Calls.create),
              (_Calls.reload, _Calls.create))
    finally:
        B._exdir = None
        shutil.rmtree(tmp, ignore_errors=True)


def test_autoload_hook_loads_bridge():
    # The startup hook lives beside the modules folder in an installed layout.
    tmp = tempfile.mkdtemp(prefix="spz_painter_auto_")
    try:
        root = os.path.join(tmp, "python")
        I.install(SHIP, root)
        import importlib.util
        # Painter starts with a clean interpreter; drop the modules this harness already imported
        # from the ship folder so the hook must resolve the installed copy.
        for m in ("spz_painter_bridge", "spz_http"):
            sys.modules.pop(m, None)
        path = os.path.join(root, "startup", "spz_go_autoload.py")
        spec = importlib.util.spec_from_file_location("spz_go_autoload_test", path)
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        mod.start_plugin()
        check("autoload: start_plugin imports the bridge from modules/SpzGo",
              mod._bridge is not None and os.path.normcase(os.path.dirname(mod._bridge.__file__))
              == os.path.normcase(os.path.join(root, "modules", "SpzGo")),
              getattr(mod._bridge, "__file__", None))
        mod.close_plugin()
        check("autoload: close_plugin clears the bridge ref", mod._bridge is None)
    finally:
        B.close_plugin()
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    test_installer()
    test_log_discovery_beats_documents()
    test_version_parse()
    test_pick_preset_uses_attributes()
    test_pick_preset_never_falls_back_to_2d_view()
    test_texture_set_name_no_deprecation_call()
    test_export_config()
    test_open_or_reload_paths()
    test_stuck_busy_flag_expires()
    test_pull_request_lifecycle()
    test_stale_stamp_is_not_reimported()
    test_autoload_hook_loads_bridge()
    print("")
    if FAILS:
        print("FAILED: %d check(s): %s" % (len(FAILS), ", ".join(FAILS)))
        return 1
    print("ALL PASS")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
