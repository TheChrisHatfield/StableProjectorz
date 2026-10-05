"""Static wiring checks for TextureSynthesisSPZ (run: python deep_wiring_checks.py)."""

from __future__ import annotations

import os
import shutil
import sys
import tempfile
import urllib.error

_ROOT = os.path.dirname(os.path.abspath(__file__))
_INIT = os.path.join(_ROOT, "__init__.py")


def _read(path: str) -> str:
    with open(path, "r", encoding="utf-8") as f:
        return f.read()


def check(ok: bool, msg: str) -> None:
    if not ok:
        raise SystemExit(f"FAIL: {msg}")
    print(f"OK: {msg}")


def main() -> None:
    init = _read(_INIT)

    check("ADDON_ID = \"TextureSynthesisSPZ\"" in init, "addon id")
    check("create_panel(ADDON_ID" in init, "register creates ribbon panel")
    check("_batch_stop.clear()" in init, "register clears leftover cancel flag")
    check("def build_positive_prompt" in init, "prompt builder is testable")
    check("colormap" in init and "normalmap" in init and "roughmap" in init, "HF trigger tokens")
    check("_panel_text(" in init, "panel text distinguishes blank vs missing")
    check('subject or base["subject"]' not in init, "cleared subject must not silently become the default subject")
    check("_raw_png_path(settings, map_key, create=True)" in init, "mkdir only when actually exporting")
    check("os.makedirs(raw_dir, exist_ok=True)" in init, "export still creates the raw folder")
    check('_panel.add_slider("LoRA weight"' in init, "LoRA weight stays on the main strip")
    check('_panel.add_text_input("Subject", settings["subject"], grow=True, tooltip=' in init, "Subject prompt grows with the text")
    check('tooltip=_HOVER["subject"]' in init, "Subject has a hover tip")
    check("def _map_hover_tip(" in init, "map icons explain albedo versus the other maps")
    check('_panel.add_dropdown("View phrase"' in init, "View phrase is a preset dropdown, not a blank to memorize")
    check("def _view_phrase_strip_norms" in init, "changing View phrase must strip the previous camera sentence")
    check("VIEW_PHRASE_PRESETS" in init and "a front right view" in init, "View phrase dropdown includes traditional camera templates")
    check("adv_host.add_slider" not in init, "LoRA weight is not buried in Advanced")
    check('add_foldout("Advanced", start_open=True, tooltip=' in init, "Advanced is seeded open so LoRA filename TMP gets a real rect")
    check("collapse_foldout(adv)" in init, "Advanced collapses after widgets so LoRA filename is not on the main strip")
    check("if adv else _panel" not in init, "failed Advanced foldout must not dump LoRA filename onto the main panel")
    check('_panel.add_text_input("LoRA name"' not in init, "LoRA filename is not a top-level field that is easy to erase")
    check("keep_blank=False" in init and "_resolve_lora_name" in init, "blank LoRA filename falls back to the condensed default")
    check("add_art_icon(" in init, "map types use labeled art-icon cells")
    check("add_art_icon_row(" in init, "art-icon grid on the ribbon panel")
    check("set_art_icon_image" in init, "exported PNG refreshes the map cell")
    check("_restore_existing_map_previews(settings)" in init, "register restores previews without stealing last_map_key")
    check("last_map_key" in init, "Export UV remembers the last generated slot across reload")
    check("epoch != _run_epoch" in init, "reload invalidates leftover generate/export threads")
    check("_batch_thread = None" in init, "reload drops leftover batch thread handle so Generate all is not stuck")
    check("_refresh_art_icon(key, written)" in init, "register restores existing map previews")
    check('host.add_button("Albedo"' not in init, "map gens are not a foldout of text buttons")
    check("def _generate_map_worker" in init, "map gen returns before Unity prompt RPCs so HTTP invoke_callback cannot 8s-false-fail")
    gen_fn = init.split("def _generate_map(", 1)[1].split("def _generate_map_worker", 1)[0]
    check("_release_pipeline()" in gen_fn, "failed map-thread start must not leave every later map click stuck")
    check("this map did not leave the previous texture" in init, "duplicate UV warning does not blame a low re-think after derive eases it")
    check('name=f"{ADDON_ID}-gen-{map_key}"' in init, "albedo worker is a daemon thread")
    check("def _encode_pack_worker" in init, "PBR encode returns before Pillow so HTTP invoke_callback cannot false-fail")
    check("def _export_current_worker" in init, "Export UV now returns before Save_MGR wait so HTTP cannot false-fail")
    check('name=f"{ADDON_ID}-encode"' in init, "encode worker is a daemon thread")
    check("export_projection_textures_to_path" in init, "headless UV export RPC")
    check("trigger_generation" in init, "calls SPZ generate")
    check("get_positive_prompt" in init, "map gen reads the live right-hand prompt before injecting")
    check("Could not start generation" in init, "prompt/trigger RPC exceptions must toast instead of dying in the worker")
    check("global _panel, _el, _run_epoch, _batch_thread, _pipeline_busy" in init, "unregister must drop the pipeline claim")
    check("Could not read the live prompt" in init, "failed get_positive_prompt must not substitute Subject")
    check("for piece in _split_prompt_bits(extra)" in init, "map extra is split so trigger tokens are not duplicated")
    check("set_positive_prompt" in init and "set_negative_prompt" in init, "prompt RPC path")
    check("_wait_until_generation_finishes" in init, "wait requires gen to run then finish")
    check("_resolve_written_png" in init, "UDIM tile names resolve after export")
    check("if ok:\n        _raw_exports" not in init, "no false-success export without a file")
    check("Long-op socket timeout is 300s" in init, "do not retry a 300s UV export timeout 40 times")
    check("TCP can return success a beat before the PNG is visible" in init, "export keeps polling after RPC success until the PNG exists")
    check("unknown_polls" in init, "generation wait must not treat RPC exceptions as idle")
    check("_try_claim_pipeline" in init, "pipeline claim blocks overlapping gens")
    check("OpenGL normals" in init, "OpenGL Y-flip is opt-in")
    check('"normal_opengl": False' in init, "do not invert normals by default")
    check("_el[\"pillow_status\"]" in init, "Export & PBR shows a live Pillow installed indicator")
    check("_el[\"pillow_action\"]" in init, "Pillow action button id is kept so pip can relabel it")
    check("read_only=True" in init, "Pillow status field is not a fake editable setting")
    check("global _panel, _el, _pipeline_busy, _run_epoch, _batch_thread, _pillow_busy, _lora_busy, _lora_job, _view_phrase_inject" in init, "register assigns the Pillow pip lock, not a local")
    check("if not _ensure_texture_lora_ready(settings):" in init, "map gen waits for the published LoRA")
    check("create=True, extra_dirs=extra" in init, "download may create models/Lora")
    check("if create:" in init, "status probe does not mkdir LoRA folders")
    check("refusing to create a stray directory" in init, "remote/shim Data path does not grow a local LoRA folder")
    check("?download=true" in init, "Hugging Face resolve URL asks for the file, not the blob page")
    check("_lora_bytes_look_like_html" in init, "HTML error pages are not treated as a LoRA")
    check("_sd_http_base_from_endpoint" in init, "IPv6 SERV endpoints are testable")
    check("c1f40e733cde9baf58099f957355baaaacfcde1b07d6133e0b45eef37b6241be" in init, "download is checked against the published hash")
    check("def _existing_lora_file_dir" in init, "a leftover LoRA file is replaced in place")
    check("_LORA_URLS" in init, "download retries the resolve URL without ?download=true")
    check("def _is_models_root" in init, "Data path may already be the models folder")
    check("def _normalize_fs_path" in init, "quoted and %VAR% Data paths are expanded")
    check("def _lora_dirs_from_commandline" in init, "Forge --lora-dir is honored")
    check("point SERV at Forge, not Comfy" in init, "HTML sysinfo is not treated as Forge")
    check("Could not start Pillow pip" in init, "failed Thread.start must release the pip lock")
    check("def uninstall_pillow" in init, "Export & PBR can uninstall Pillow")
    check('pip", "uninstall", "-y", "pillow"' in init, "uninstall uses pip -y so HTTP invoke can return immediately")
    check("def _pillow_pkg_present" in init, "uninstall must not import _imaging.pyd before pip")
    check("encoding=\"utf-8\"" in init and "errors=\"replace\"" in init, "pip stderr must not UnicodeDecode-crash on Windows")
    check("CREATE_NO_WINDOW" in init, "pip must not flash a console over the viewport")
    check("_el[\"pillow_uninstall\"]" in init, "Uninstall Pillow button id is kept for relabel")
    check("def release_pillow" in _read(os.path.join(_ROOT, "pbr_encoder.py")), "encoder drops cached PIL after uninstall")
    check("Installed — full PBR encode" in init and "Not installed — maps copy names only" in init, "Pillow status copy is honest")

    spz_path = os.path.normpath(os.path.join(_ROOT, "..", "..", "AddonSystem", "spz.py"))
    if os.path.isfile(spz_path):
        spz_txt = _read(spz_path)
        check("def _rpc_ok(" in spz_txt, "RPC success helper does not .get() a non-dict result")
        check('"spz.cmd.export_projection_textures_to_path"' in spz_txt, "to-path UV export uses the 300s long-op socket timeout")
        check("def add_art_icon(" in spz_txt, "spz.py Panel.add_art_icon")
        check("def collapse_foldout(" in spz_txt, "spz.py can collapse a drop-tab after seeding widgets")
        check("isinstance(result, str)" in spz_txt, "get_positive_prompt accepts a raw string result")
        check("isinstance(result, dict)" in spz_txt, "get_positive_prompt does not .get() a non-dict RPC result")
        check("def add_art_icon_row(" in spz_txt, "spz.py Panel.add_art_icon_row")
        check("def set_art_icon_image(" in spz_txt, "spz.py Panel.set_art_icon_image")

    server_path = os.path.normpath(os.path.join(_ROOT, "..", "..", "AddonSystem", "addon_server.py"))
    if os.path.isfile(server_path):
        server = _read(server_path)
        check("importlib.invalidate_caches()" in server, "HTTP reload drops bytecode so prompt-template edits apply")
        check('sys.modules.pop(f"addon_{addon_id}", None)' in server, "reload pops the old addon module name")
        check("_addon_lifecycle_lock" in server, "button callbacks do not share the notify registry lock")
        sys.path.insert(0, os.path.dirname(server_path))
        import addon_server  # noqa: WPS433
        addon_server.self_check_notify_during_callback()
        check(True, "value-change notify is not stuck behind a button callback")
        addon_server.self_check_reload_aborts_when_unregister_fails()
        check(True, "a failed unregister does not stack a second add-on panel")

    socket_path = os.path.normpath(
        os.path.join(_ROOT, "..", "..", "..", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs")
    )
    if os.path.isfile(socket_path):
        sock = _read(socket_path)
        check("spz.cmd.export_projection_textures_to_path" in sock, "TCP handles to-path UV export")
        check("Texture-only exports never write an FBX" in sock, "texture-only success is not mesh-written")
        check("spz.ui.add_art_icon" in sock and "spz.ui.add_art_icon_row" in sock, "TCP hosts art-icon RPCs")
        check("spz.ui.collapse_foldout" in sock, "TCP can collapse a drop-tab after widgets are seeded")
        check("spz.ui.set_art_icon_image" in sock, "TCP can set art-icon preview PNG")
        check('@params["tooltip"]' in sock, "widget RPCs forward a hover tip")

    fast_path = os.path.normpath(
        os.path.join(_ROOT, "..", "..", "..", "_gm", "Features", "AddonSystem", "FastPath_API.cs")
    )
    if os.path.isfile(fast_path):
        fast = _read(fast_path)
        check("sdHub._generating || sdHub._finalPreparations_beforeGen" in fast, "IsGenerating counts prep")

    from __init__ import (  # noqa: WPS433
        VIEW_PHRASE_NONE_LABEL,
        VIEW_PHRASE_PRESETS,
        _DEFAULT_LORA_NAME,
        _pip_err_tail,
        _resolve_lora_name,
        _resolve_lora_tag_style,
        _resolve_written_png,
        _safe_export_subdir,
        _view_phrase_index,
        _view_phrase_labels,
        _resolve_view_phrase,
        _split_saved_view_phrase,
        _wait_until_generation_finishes,
        _batch_stop,
        build_positive_prompt,
        format_lora_tag,
        _DEFAULT_SETTINGS,
        _bit_is_foreign_map_prose,
        _is_lora_tag_for,
        _MAP_DENOISE_FLOOR,
        _NON_ALBEDO_DENOISE,
        _DERIVE_DENOISE,
        _denoising_from_options,
        _denoise_target,
        _map_denoise_target,
        _png_fingerprint,
        _park_plan,
        _tile_arm_plan,
        _cn_model_is_tile,
        _snip_appearance,
        _cn_model_parks_for_non_albedo,
        _apply_consistency_gate,
        _restore_consistency_gate,
        _remember_completed_map,
        _sd_http_base_from_endpoint,
        _require_local_webui_data_path,
        _lora_install_dir,
        _lora_bytes_look_like_html,
        _lora_status_text_for_path,
        _ensure_texture_lora_ready,
        _webui_path_candidates_from_sysinfo,
        _resolve_local_webui_data_path,
        _existing_lora_file_dir,
        _is_models_root,
        _http_fail_text,
        _normalize_fs_path,
        _lora_dirs_from_commandline,
        _parse_sysinfo_payload,
        _find_lora_named,
        _LORA_FILE,
    )

    check(
        _sd_http_base_from_endpoint({"success": True, "ip": "::1", "port": 7860}) == "http://[::1]:7860",
        "IPv6 Forge URL is bracketed",
    )
    check(
        _sd_http_base_from_endpoint({"success": True, "ip": "127.0.0.1:7860", "port": 7860}) == "http://127.0.0.1:7860",
        "host:port pasted into the IP field is not treated as IPv6",
    )
    check(
        _sd_http_base_from_endpoint({"success": True, "ip": "http://127.0.0.1", "port": 7860}) == "http://127.0.0.1:7860",
        "scheme on the SERV IP is stripped",
    )
    bad_port = False
    try:
        _sd_http_base_from_endpoint({"success": True, "ip": "127.0.0.1", "port": 0})
    except RuntimeError:
        bad_port = True
    check(bad_port, "port 0 is not a Forge URL")
    stale = False
    try:
        _sd_http_base_from_endpoint({"success": False, "ip": "127.0.0.1", "port": 7860})
    except RuntimeError:
        stale = True
    check(stale, "stale SERV ip is not used when get_sd_connection failed")
    check(_lora_bytes_look_like_html(b"<!DOCTYPE html><html>login</html>"), "HF HTML error pages are rejected")
    check(not _lora_bytes_look_like_html(b"8\x00\x00\x00"), "safetensors prefix is not treated as HTML")
    try:
        raise urllib.error.HTTPError("https://example.invalid/lora", 404, "Not Found", hdrs=None, fp=None)
    except urllib.error.HTTPError as http_err:
        check("404" in _http_fail_text(http_err), "Hugging Face HTTP errors keep the status code")
    page = False
    try:
        _parse_sysinfo_payload("<html>ok</html>")
    except RuntimeError as exc:
        page = "Forge" in str(exc) and "Comfy" in str(exc)
    check(page, "HTML sysinfo tells the user SERV is not Forge")
    probe = tempfile.mkdtemp(prefix="ts-lora-")
    try:
        missing = False
        try:
            _require_local_webui_data_path(probe)
        except RuntimeError:
            missing = True
        check(missing, "empty data path does not grow a stray LoRA folder")
        os.makedirs(os.path.join(probe, "models"))
        webui = _require_local_webui_data_path(probe)
        dest = _lora_install_dir(webui, create=False)
        check(
            os.path.normpath(dest) == os.path.normpath(os.path.join(webui, "models", "Lora")),
            "default install dir is models/Lora",
        )
        check(not os.path.isdir(dest), "status/install probe does not mkdir until download")
        created = _lora_install_dir(webui, create=True)
        check(os.path.isdir(created), "download may create models/Lora")
        check(_lora_status_text_for_path(webui).startswith("Not installed"), "missing file is honest")
        bogus = os.path.join(created, _LORA_FILE)
        with open(bogus, "wb") as handle:
            handle.write(b"not-a-lora")
        check("not the published" in _lora_status_text_for_path(webui), "wrong file is not reported as installed")
        check(
            os.path.normpath(_existing_lora_file_dir(webui)) == os.path.normpath(created),
            "reinstall overwrites the existing LoRA file instead of growing a second folder",
        )
        check(
            not _ensure_texture_lora_ready({"lora_name": _DEFAULT_LORA_NAME}, data_path=webui),
            "missing default LoRA must not start a map gen",
        )
        check(
            not _ensure_texture_lora_ready({"lora_name": "my-custom-lora"}, data_path=webui),
            "missing custom LoRA filename fails closed",
        )
        custom = os.path.join(created, "my-custom-lora.safetensors")
        with open(custom, "wb") as handle:
            handle.write(b"x")
        check(
            _ensure_texture_lora_ready({"lora_name": "my-custom-lora"}, data_path=webui),
            "a custom Advanced filename only needs to exist on disk",
        )
        ghost = tempfile.mkdtemp(prefix="ts-ghost-")
        try:
            check(
                not _ensure_texture_lora_ready({"lora_name": _DEFAULT_LORA_NAME}, data_path=ghost),
                "unreadable Forge folder fails closed",
            )
        finally:
            shutil.rmtree(ghost, ignore_errors=True)
        models_root = tempfile.mkdtemp(prefix="ts-models-")
        try:
            os.makedirs(os.path.join(models_root, "Stable-diffusion"))
            check(_is_models_root(models_root), "a models tree without a nested models/ folder is still valid")
            rooted = _lora_install_dir(models_root, create=True)
            check(
                os.path.normpath(rooted) == os.path.normpath(os.path.join(models_root, "Lora")),
                "Data path that is already models/ installs into Lora not models/models/Lora",
            )
        finally:
            shutil.rmtree(models_root, ignore_errors=True)
        script_only = tempfile.mkdtemp(prefix="ts-script-")
        try:
            os.makedirs(os.path.join(script_only, "models"))
            resolved = _resolve_local_webui_data_path(
                _webui_path_candidates_from_sysinfo(
                    {"Data path": "/not/on/this/pc", "Script path": script_only}
                )
            )
            check(os.path.normpath(resolved) == os.path.normpath(script_only), "sysinfo Script path is a fallback when Data path is unusable")
            quoted = _resolve_local_webui_data_path(
                _webui_path_candidates_from_sysinfo({"Data path": '"' + script_only + '"'})
            )
            check(os.path.normpath(quoted) == os.path.normpath(script_only), "quoted Data path still resolves")
            from_file = _resolve_local_webui_data_path(
                _webui_path_candidates_from_sysinfo({"Script path": os.path.join(script_only, "launch.py")})
            )
            check(os.path.normpath(from_file) == os.path.normpath(script_only), "Script path launch.py uses its folder")
            extra_dir = tempfile.mkdtemp(prefix="ts-loradir-")
            try:
                with open(os.path.join(extra_dir, "custom-extra.safetensors"), "wb") as handle:
                    handle.write(b"x")
                found = _find_lora_named(script_only, "custom-extra", extra_dirs=[extra_dir])
                check(os.path.isfile(found), "--lora-dir is searched for a custom LoRA")
                check(
                    _lora_dirs_from_commandline(["--api", "--lora-dir", extra_dir]) == [extra_dir],
                    "sysinfo Commandline --lora-dir is parsed",
                )
            finally:
                shutil.rmtree(extra_dir, ignore_errors=True)
        finally:
            shutil.rmtree(script_only, ignore_errors=True)
    finally:
        shutil.rmtree(probe, ignore_errors=True)

    settings = {
        "lora_name": "texture-synthesis-3d-base-condensed",
        "lora_weight": 1.0,
        "view_phrase": "",
        "subject": "full-body stylized hand-painted texture of a bald male character",
        "lora_tag_style": "plain",
    }
    pos = build_positive_prompt("albedo", settings)
    check("colormap, albedo map, muted realistic colors" in pos, "albedo basis tokens")
    check(
        "<lora:texture-synthesis-3d-base-condensed:1>" in pos,
        "Forge extra-networks require angle LoRA tags",
    )
    check(_resolve_lora_tag_style("plain") == "angle", "saved plain tag style must not skip the extra-network load")
    check(_resolve_lora_name("") == _DEFAULT_LORA_NAME, "empty LoRA filename resolves to the condensed default")
    check(
        _resolve_lora_name("texture-synthesis-3d-base-condensed.safetensors") == _DEFAULT_LORA_NAME,
        "paste with .safetensors still matches the Forge extra-network alias",
    )
    check(
        "<lora:texture-synthesis-3d-base-condensed:1>"
        in build_positive_prompt("albedo", {**settings, "lora_name": "  "}),
        "erased LoRA filename still injects the condensed angle tag",
    )
    check("bald male character" in pos, "subject in prompt")
    check("a front right view" not in pos, "empty view phrase is omitted")
    check(_view_phrase_index("") == 0, "none is the first View phrase preset")
    check(_view_phrase_labels()[0] == VIEW_PHRASE_NONE_LABEL, "empty inject is labeled (none)")
    check("a front right view" in VIEW_PHRASE_PRESETS, "front-right is a selectable template")
    check(_view_phrase_index("a front right view") == VIEW_PHRASE_PRESETS.index("a front right view"), "saved front-right restores the same dropdown row")
    extra_ix, extra_custom = _split_saved_view_phrase("from above, slight 3/4")
    check(extra_ix == 0 and extra_custom == "from above, slight 3/4", "unknown saved phrase lands in the custom field")
    check(_resolve_view_phrase("over the shoulder", 2, "") == "over the shoulder", "non-empty custom view phrase overrides the dropdown")
    check(_resolve_view_phrase("  ", 2, "") == VIEW_PHRASE_PRESETS[2], "blank custom defers to the selected preset")
    check(
        "a front right view" in build_positive_prompt("albedo", {**settings, "view_phrase": "a front right view"}),
        "picked View phrase is injected with the map tokens",
    )
    swapped = build_positive_prompt(
        "albedo",
        {**settings, "view_phrase": "a back view"},
        existing="colormap, a front view, rusty barrel",
    )
    check("a back view" in swapped and "a front view" not in swapped, "switching View phrase replaces the old camera sentence")
    check("rusty barrel" in swapped, "prose survives a View phrase switch")
    cleared = build_positive_prompt(
        "albedo",
        {**settings, "view_phrase": ""},
        existing="colormap, a three-quarter view, rusty barrel",
    )
    check("a three-quarter view" not in cleared, "(none) strips a leftover camera template")
    check(_resolve_view_phrase("", 2.0, "") == VIEW_PHRASE_PRESETS[2], "dropdown index may arrive as a float from JSON")
    live = (
        "colormap, albedo map, muted realistic colors, "
        "lora:texture-synthesis-3d-base-condensed:1, "
        "full-body stylized hand-painted texture of a bald male character"
    )
    merged = build_positive_prompt("albedo", settings, existing=live)
    check("colormap" in merged and merged.count("colormap") == 1, "do not stack colormap if the right-hand prompt already has it")
    check("<lora:texture-synthesis-3d-base-condensed:1>" in merged, "replace leftover plain LoRA text with a Forge extra-network tag")
    check(merged.count("texture-synthesis-3d-base-condensed") == 1, "do not keep both plain and angle LoRA tags")
    check(merged.count("bald male character") == 1, "do not duplicate Subject already in the live prompt")
    switched = build_positive_prompt("normal", settings, existing=live)
    check("normalmap" in switched and "colormap" not in switched, "switching maps replaces map tokens, keeps prose")
    check("bald male character" in switched, "established prompt body survives a map switch")
    albedo_loaded = build_positive_prompt(
        "normal",
        settings,
        existing=(
            "colormap, professional albedo texture for NPR rendering, "
            "full-body stylized hand-painted texture of a bald male character"
        ),
    )
    check("professional albedo texture" not in albedo_loaded, "do not keep albedo-only prose on a normal gen")
    check("bald male character" in albedo_loaded, "character prose survives stripping albedo leftovers")
    from_subject = build_positive_prompt("normal", {**settings, "subject": _DEFAULT_SETTINGS["subject"]})
    check("professional albedo texture" not in from_subject, "Subject albedo clause must not ride along on other maps")
    check("bald male character" in from_subject, "non-albedo gen still keeps the character description")
    check("warm skin" not in from_subject, "skin-tone albedo prose stays off normal/roughness/metal maps")
    check("hand-painted" not in from_subject, "hand-painted albedo wording stays off the other maps")
    check(
        "warm skin" in build_positive_prompt("albedo", {**settings, "subject": _DEFAULT_SETTINGS["subject"]}),
        "albedo gen keeps the skin prompt the portrait needs",
    )
    check(
        "professional albedo texture"
        in build_positive_prompt("albedo", {**settings, "subject": _DEFAULT_SETTINGS["subject"]}),
        "albedo gen still uses the albedo Subject clause",
    )
    other = build_positive_prompt(
        "albedo",
        {**settings, "subject": "unused default subject"},
        existing="rusty iron barrel, industrial",
    )
    check("rusty iron barrel" in other, "live right-hand prompt is the body when already set")
    check("unused default subject" not in other, "do not append Subject on top of an established prompt")
    wrapped = build_positive_prompt("albedo", settings, existing={"prompt": "rusty iron barrel, industrial"})
    check("rusty iron barrel" in wrapped, "RPC prompt dict unwraps to live text")
    check(build_positive_prompt("albedo", settings, existing=None).count("bald male") == 1, "None live prompt falls back to Subject")
    rough = build_positive_prompt("roughness", settings)
    check(rough.count("roughmap") == 1, "roughness extra must not re-append the trigger token")
    check("black and white" in rough and "small roughness variations" in rough, "roughness extra pieces stay after split")
    pos_n = build_positive_prompt("normal", {**settings, "lora_tag_style": "angle"})
    check("<lora:texture-synthesis-3d-base-condensed:1>" in pos_n, "angle LoRA tag still works")
    check("normalmap" in pos_n, "normal trigger in prompt")
    plain = format_lora_tag("foo", 1.0, "plain")
    check(plain == "lora:foo:1", "plain lora tag style")
    class _PipOut:
        stderr = "head " + ("x" * 400) + " PermissionError: [WinError 5]"
        stdout = ""

    tail = _pip_err_tail(_PipOut())
    check(tail.startswith("…"), "pip error toast uses the traceback tail, not pip's first frame")
    check("WinError" in tail, "Windows file-lock errors must survive truncation")

    class _SeqSd:
        def __init__(self, seq):
            self.seq = list(seq)

        def is_generating(self):
            if self.seq:
                return self.seq.pop(0)
            return False

    check(
        _wait_until_generation_finishes(_SeqSd([True, True, False]), poll=0.01, timeout=2.0, never_busy_grace=5.0),
        "wait returns after busy then idle",
    )
    class _AlwaysBusy:
        def is_generating(self):
            return True

    check(
        not _wait_until_generation_finishes(_AlwaysBusy(), poll=0.01, timeout=0.05, never_busy_grace=5.0),
        "wait fails closed on timeout while still busy",
    )
    check(
        not _wait_until_generation_finishes(
            _SeqSd([True, True, False]), poll=0.01, timeout=2.0, never_busy_grace=5.0, epoch=-1
        ),
        "stale reload epoch must not export a leftover gen into the new session",
    )

    class _BoomSd:
        def is_generating(self):
            raise RuntimeError("rpc down")

    check(
        not _wait_until_generation_finishes(_BoomSd(), poll=0.01, timeout=2.0, never_busy_grace=5.0),
        "wait fails closed when is_generating keeps throwing",
    )

    class _NeverBusy:
        def is_generating(self):
            return False

    check(
        not _wait_until_generation_finishes(_NeverBusy(), poll=0.01, timeout=2.0, never_busy_grace=0.05),
        "never-busy must not export — that stamps the previous UV onto this map slot",
    )
    _batch_stop.set()
    try:
        check(
            _wait_until_generation_finishes(
                _SeqSd([True, True, False]), poll=0.01, timeout=2.0, never_busy_grace=5.0
            ),
            "cancel waits for the map that is already generating",
        )
        check(
            not _wait_until_generation_finishes(
                _NeverBusy(), poll=0.01, timeout=2.0, never_busy_grace=5.0
            ),
            "cancel before the gen starts must not export a stale UV",
        )
    finally:
        _batch_stop.clear()

    scratch = tempfile.mkdtemp(prefix="spz_texsyn_")
    try:
        exact = os.path.join(scratch, "hero_normal.png")
        with open(exact, "w", encoding="utf-8") as f:
            f.write("x")
        check(_resolve_written_png(exact) == exact, "exact PNG path resolves")
        missing = os.path.join(scratch, "hero_albedo.png")
        tiled = os.path.join(scratch, "hero_albedo_1001.png")
        with open(tiled, "w", encoding="utf-8") as f:
            f.write("x")
        ao = os.path.join(scratch, "hero_albedo_AO.png")
        with open(ao, "w", encoding="utf-8") as f:
            f.write("ao")
        resolved = _resolve_written_png(missing)
        check(resolved == tiled, "UDIM tile wins over missing exact path")
        check(resolved != ao, "AO sidecar is not treated as the map")
        ao_want = os.path.join(scratch, "hero_ao.png")
        check(_resolve_written_png(ao_want) is None, "hero_ao must not resolve to hero_albedo.png")
        ao_tile = os.path.join(scratch, "hero_ao_1001.png")
        with open(ao_tile, "w", encoding="utf-8") as f:
            f.write("ao-udim")
        check(_resolve_written_png(ao_want) == ao_tile, "AO UDIM tile still resolves when the exact PNG is missing")
        same_a = os.path.join(scratch, "a.png")
        same_b = os.path.join(scratch, "b.png")
        with open(same_a, "wb") as f:
            f.write(b"same-bytes")
        with open(same_b, "wb") as f:
            f.write(b"same-bytes")
        other = os.path.join(scratch, "c.png")
        with open(other, "wb") as f:
            f.write(b"different")
        check(_png_fingerprint(same_a) == _png_fingerprint(same_b), "identical UV bytes share a fingerprint")
        check(_png_fingerprint(same_a) != _png_fingerprint(other), "different UV bytes do not share a fingerprint")
    finally:
        shutil.rmtree(scratch, ignore_errors=True)

    check(_safe_export_subdir("../secret") == "TextureSynthesisExports", "reject parent-path export folder")
    check(_safe_export_subdir("PbrOut") == "PbrOut", "allow simple export folder names")

    from pbr_encoder import DCC_FILE_NAMES, PACK_LABEL_MAP, build_pbr_pack, pillow_available  # noqa: WPS433

    check("BaseColor.png" in DCC_FILE_NAMES.values(), "DCC base color name")
    check(DCC_FILE_NAMES.get("specular") == "Specular.png", "DCC specular name")
    check(PACK_LABEL_MAP.get("specular") == "specular", "Painter pack labels include specular")
    check(callable(pillow_available), "encoder retries Pillow import after pip")
    check('"version": "0.4.5"' in _read(os.path.join(_ROOT, "addon.json")), "add-on catalog version matches LoRA install")
    check("Derive maps from final UV" in init, "derive switch is on the Texture Synthesis panel")
    check("def _tile_arm_plan" in init, "a loaded tile ControlNet can follow the finished UV")
    repo = os.path.abspath(os.path.join(_ROOT, "..", "..", "..", ".."))
    fast = _read(os.path.join(repo, "Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs"))
    sock = _read(os.path.join(repo, "Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"))
    spz_py = _read(os.path.join(repo, "Assets", "StreamingAssets", "AddonSystem", "spz.py"))
    check("SetControlNetWhatToSend" in fast, "Unity can point a ControlNet unit at ContentCam")
    check("unit.ToggleSection();" in fast, "ControlNet enable stays on the shared toggle path")
    check("spz.cmd.set_controlnet_unit_what_to_send" in sock, "addon socket exposes what-to-send")
    check("def set_controlnet_what_to_send" in spz_py, "Python client can set ControlNet what-to-send")
    check("def _apply_consistency_gate" in init, "non-albedo maps park IP-Adapter and restore it after")
    check('if map_key == "albedo"' in init, "albedo keeps the user's ControlNet and re-think")
    live_units = [
        {"index": 0, "model": "diffusers_xl_depth_full", "enabled": True, "weight": 1.0},
        {"index": 1, "model": "ip-adapter-plus_sdxl_vit-h", "enabled": True, "weight": 0.3},
        {"index": 2, "model": "ip-adapter-plus-face_sdxl_vit-h", "enabled": True, "weight": 1.09},
    ]
    parked = _park_plan(live_units)
    check([u["index"] for u in parked] == [1, 2], "depth stays; both IP-Adapter units park")
    check(not _cn_model_parks_for_non_albedo("diffusers_xl_depth_full"), "depth ControlNet is not appearance lock")
    check(_park_plan([{"index": 1, "model": "ip-adapter-plus_sdxl_vit-h", "enabled": False, "weight": 0.3}]) == [], "a disabled IP-Adapter is left alone")
    check(_denoise_target(0.6, _NON_ALBEDO_DENOISE) == _NON_ALBEDO_DENOISE, "non-albedo re-think floor is above the albedo reprint range")
    check(_map_denoise_target(0.9, True) == _DERIVE_DENOISE, "derive eases a high re-think onto the finished UV")
    check(_map_denoise_target(0.6, True) is None, "derive keeps a careful re-think")
    check(_map_denoise_target(0.4, False) == _NON_ALBEDO_DENOISE, "derive off still raises a low re-think")
    tile_units = [
        {"index": 0, "model": "diffusers_xl_depth_full", "enabled": True, "weight": 1.0, "what_to_send": "Depth"},
        {"index": 3, "model": "control_v11f1e_sd15_tile", "enabled": True, "weight": 0.8, "what_to_send": "Depth"},
        {"index": 4, "model": "ip-adapter-plus_sdxl_vit-h", "enabled": True, "weight": 0.3, "what_to_send": "ContentCam"},
    ]
    tile_plan = _tile_arm_plan(tile_units)
    check(tile_plan is not None and tile_plan["index"] == 3, "an enabled tile unit is retargeted; depth and IP-Adapter are not")
    check(_tile_arm_plan([{"index": 0, "model": "diffusers_xl_depth_full", "enabled": True, "what_to_send": "Depth"}]) is None, "depth is not treated as tile")
    check(_tile_arm_plan([{"index": 3, "model": "control_v11f1e_sd15_tile", "enabled": False, "what_to_send": "Depth"}]) is None, "a switched-off tile unit stays off")
    check(not _cn_model_is_tile("versatile_depth_xl"), "versatile is not a tile ControlNet")
    check(_tile_arm_plan([{"index": 3, "model": "control_v11f1e_sd15_tile", "enabled": True, "what_to_send": ""}]) is None, "tile is not armed when the previous image cannot be restored")
    check(_snip_appearance("smooth warm skin tones across head and body", "normal") == "", "skin clause drops on a normal map")
    check("bald male" in _snip_appearance("full-body stylized hand-painted texture of a bald male character", "normal"), "character name survives the appearance snip")
    check("hand-painted" in _snip_appearance("hand-painted bald male", "albedo"), "albedo snip is a no-op")

    class _GateSd:
        def __init__(self):
            self.positive = "warm skin, bald male character"
            self.negative = "blurry"
            self.sets = []

        def get_positive_prompt(self):
            return self.positive

        def get_negative_prompt(self):
            return self.negative

        def set_positive_prompt(self, prompt):
            self.sets.append(("positive", prompt))
            self.positive = prompt
            return True

        def set_negative_prompt(self, prompt):
            self.sets.append(("negative", prompt))
            self.negative = prompt
            return True

        def get_generation_options(self):
            return {"success": True, "denoising_strength": 0.95}

        def controlnet_unit_count(self):
            return {"success": True, "count": 1}

        def get_controlnet_model(self, index):
            return {"success": True, "model": "ip-adapter-plus-face_sdxl_vit-h"}

        def get_controlnet_enabled(self, index):
            return {"success": True, "enabled": True}

        def get_controlnet_weight(self, index):
            return {"success": True, "weight": 1.09}

        def set_controlnet_enabled(self, index, enabled):
            self.sets.append(("cn", index, enabled))
            return True

        def set_controlnet_weight(self, index, weight):
            self.sets.append(("cnw", index, weight))
            return True

    gate_sd = _GateSd()
    albedo_snap = _apply_consistency_gate(gate_sd, "albedo")
    check(albedo_snap.get("prompts") is None, "albedo does not snapshot or replace the portrait prompt")
    check(gate_sd.sets == [], "albedo does not touch ControlNet")
    normal_snap = _apply_consistency_gate(gate_sd, "normal")
    check(normal_snap["prompts"]["positive"] == "warm skin, bald male character", "normal remembers the albedo prompt")
    check(("cn", 0, False) in gate_sd.sets, "normal parks the IP-Adapter unit")
    gate_sd.positive = "normalmap, black and white"
    gate_sd.negative = "color, photograph"
    _restore_consistency_gate(gate_sd, normal_snap)
    check(gate_sd.positive == "warm skin, bald male character", "albedo positive prompt returns after the map")
    check(gate_sd.negative == "blurry", "albedo negative prompt returns after the map")
    check(("cn", 0, True) in gate_sd.sets, "IP-Adapter is enabled again after the map")
    worker = init.split("def _generate_map_worker(", 1)[1].split("def _wait_generate_then_export", 1)[0]
    check('settings["last_map_key"] = map_key' not in worker, "a failed map click must not retarget Export UV")
    check("_remember_completed_map(map_key)" in init, "the slot is remembered only after generation finishes")
    import __init__ as texsyn  # noqa: WPS433
    previous_key = texsyn._last_map_key
    previous_save = texsyn._save_settings_file
    saved = {}

    def _capture_save(payload):
        saved.clear()
        saved.update(payload)

    previous_read = texsyn._read_panel_settings
    texsyn._save_settings_file = _capture_save
    texsyn._read_panel_settings = lambda: {"asset_name": "BaldMale", "derive_from_final_uv": False}
    try:
        texsyn._last_map_key = "albedo"
        texsyn._remember_completed_map("nope")
        check(texsyn._last_map_key == "albedo" and not saved, "unknown map keys are not remembered")
        texsyn._remember_completed_map("normal")
        check(texsyn._last_map_key == "normal", "a finished normal gen becomes the Export UV slot")
        check(saved.get("last_map_key") == "normal", "the finished slot is written for the next reload")
        check(saved.get("derive_from_final_uv") is False, "finishing a map does not overwrite live panel edits")
    finally:
        texsyn._save_settings_file = previous_save
        texsyn._read_panel_settings = previous_read
        texsyn._last_map_key = previous_key

    class _DeriveSd(_GateSd):
        def __init__(self):
            super().__init__()
            self.denoise = 0.95
            self.what = {0: "Depth", 1: "Depth"}
            self.enabled = {0: True, 1: True}
            self.weight = {0: 0.8, 1: 1.09}

        def get_generation_options(self):
            return {"success": True, "denoising_strength": self.denoise}

        def set_denoising_strength(self, value):
            self.sets.append(("denoise", value))
            self.denoise = float(value)
            return True

        def controlnet_unit_count(self):
            return {"success": True, "count": 2}

        def get_controlnet_model(self, index):
            name = "control_v11f1e_sd15_tile" if index == 0 else "ip-adapter-plus-face_sdxl_vit-h"
            return {"success": True, "model": name}

        def get_controlnet_enabled(self, index):
            return {"success": True, "enabled": self.enabled[index]}

        def get_controlnet_weight(self, index):
            return {"success": True, "weight": self.weight[index]}

        def get_controlnet_what_to_send(self, index):
            return {"success": True, "what_to_send": self.what[index]}

        def set_controlnet_what_to_send(self, index, what):
            self.sets.append(("what", index, what))
            self.what[index] = what
            return True

        def set_controlnet_enabled(self, index, enabled):
            self.sets.append(("cn", index, enabled))
            self.enabled[index] = bool(enabled)
            return True

        def set_controlnet_weight(self, index, weight):
            self.sets.append(("cnw", index, weight))
            self.weight[index] = float(weight)
            return True

    derive_sd = _DeriveSd()
    albedo_derive = _apply_consistency_gate(derive_sd, "albedo", True)
    check(albedo_derive.get("tile") is None and derive_sd.sets == [], "derive does not touch albedo")
    derive_snap = _apply_consistency_gate(derive_sd, "normal", True)
    check(("denoise", _DERIVE_DENOISE) in derive_sd.sets, "derive eases re-think from 0.95 to 0.55")
    check(("what", 0, "ContentCam") in derive_sd.sets, "derive points an enabled tile unit at the finished UV")
    check(("cn", 0, True) not in derive_sd.sets, "derive does not toggle a tile unit that is already on")
    check(("cn", 1, False) in derive_sd.sets, "derive still parks IP-Adapter")
    careful = _DeriveSd()
    careful.denoise = 0.60
    careful_snap = _apply_consistency_gate(careful, "roughness", True)
    check(not any(item[0] == "denoise" for item in careful.sets), "derive leaves a 0.60 re-think alone")
    _restore_consistency_gate(derive_sd, derive_snap)
    check(derive_sd.what[0] == "Depth", "tile image source returns after the map")
    check(derive_sd.enabled[0] is True, "tile unit stays on after the map")
    check(abs(derive_sd.weight[0] - 0.8) < 0.001, "tile weight is not rewritten")
    check(abs(derive_sd.denoise - 0.95) < 0.001, "re-think returns after a derived map")
    check(derive_sd.enabled[1] is True, "IP-Adapter returns after a derived map")
    check(careful_snap.get("tile") is not None, "a careful re-think still arms tile")
    check("def _warn_if_duplicate_uv" in init, "identical UV exports must be called out")
    check(_denoise_target(0.35) == _MAP_DENOISE_FLOOR, "re-think below the floor is raised")
    check(_denoise_target(0.9) is None, "re-think already above the floor is left alone")
    check(_denoise_target(None) is None, "missing re-think reading does not invent a write")
    check(
        _denoising_from_options({"success": False, "denoising_strength": 0.2}) is None,
        "failed workflow-options RPC is not a denoise of 0.2",
    )
    check("def _resolve_lora_tag_style" in init, "saved plain LoRA tag style must be coerced")
    check('_resolve_lora_tag_style(settings.get("lora_tag_style"))' in init, "prompt build must not read lora_tag_style plain by default")
    check("def _bit_is_foreign_map_prose" in init, "map switch must drop leftover albedo texture prose")
    check("def _marker_in_normalized" in init, "albedo leftover match must use token bounds, not substring")
    check(
        not _bit_is_foreign_map_prose("non-albedo lighting", "normal"),
        "hyphenated non-albedo must not count as an albedo leftover",
    )
    check(
        _bit_is_foreign_map_prose("professional albedo texture for NPR rendering", "normal"),
        "albedo texture clause is foreign on a normal gen",
    )
    check(
        _is_lora_tag_for(
            _DEFAULT_LORA_NAME,
            "<lora:texture-synthesis-3d-base-condensed.safetensors:1>",
        ),
        "live prompt LoRA tags that include .safetensors still count as this LoRA",
    )
    tagged = build_positive_prompt(
        "albedo",
        settings,
        existing="<lora:texture-synthesis-3d-base-condensed.safetensors:0.8>, rusty barrel",
    )
    check(tagged.count("texture-synthesis-3d-base-condensed") == 1, "do not keep a .safetensors LoRA tag plus a fresh one")
    check("<lora:texture-synthesis-3d-base-condensed:1>" in tagged, "replace extension LoRA tag with the resolved alias")
    out = os.path.join(_ROOT, ".tmp_pbr_test_out")
    try:
        manifest = build_pbr_pack({}, out, "Test", {})
        check(os.path.isfile(manifest.get("manifest", "")), "manifest written")
        check(manifest.get("maps") == {}, "empty pack does not invent map files")
    finally:
        shutil.rmtree(out, ignore_errors=True)

    print("All TextureSynthesisSPZ wiring checks passed.")


if __name__ == "__main__":
    main()
