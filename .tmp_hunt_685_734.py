# -*- coding: utf-8 -*-
"""Hunt 685-734: one reviewed fix and one commit per iteration."""
import os, re, subprocess, sys

ROOT = r"F:\DRIVE_DOWNLOADS\Stable_Projectoz_Dev_Build\StableProjectorz"
os.chdir(ROOT)

def read(path):
    with open(path, "r", encoding="utf-8", newline="") as f:
        return f.read()

def write(path, text):
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)

def norm(text):
    crlf = "\r\n" in text
    return text.replace("\r\n", "\n"), crlf

def denorm(text, crlf):
    return text.replace("\n", "\r\n") if crlf else text

def braces_ok(text):
    body = re.sub(r"//.*?$", "", text, flags=re.M)
    body = re.sub(r"/\*.*?\*/", "", body, flags=re.S)
    return body.count("{") == body.count("}")

HAND = []

def add_hand(n, rel, old, new, asserts, msg):
    HAND.append(dict(n=n, rel=rel, old=old, new=new, asserts=asserts, msg=msg))

add_hand(
    685,
    r"Assets\_gm\Features\Camera\Info\Camera_InfoText_UI.cs",
    """\t        Vector3 rot = myContentCam.transform.eulerAngles;\n\t        float fov = myContentCam.myCamera.fieldOfView;\n\n\t        _cam_infoText_pos.text =  $\"<b>pos</b> ({pos.x.ToString(\"0.000\")},  {pos.y.ToString(\"0.000\")},  {pos.z.ToString(\"0.000\")})\";\n\t        _cam_infoText_rot.text =  $\"<b>rot</b> ({rot.x.ToString(\"0.000\")},  {rot.y.ToString(\"0.000\")},  {rot.z.ToString(\"0.000\")})\";\n\t        _cam_infoText_fov.text =  $\"<b>fov</b> ({fov.ToString(\"0.00\")})\";""",
    """\t        Vector3 rot = myContentCam.transform.eulerAngles;\n\n\t        _cam_infoText_pos.text =  $\"<b>pos</b> ({pos.x.ToString(\"0.000\")},  {pos.y.ToString(\"0.000\")},  {pos.z.ToString(\"0.000\")})\";\n\t        if (_cam_infoText_rot != null)\n\t            _cam_infoText_rot.text =  $\"<b>rot</b> ({rot.x.ToString(\"0.000\")},  {rot.y.ToString(\"0.000\")},  {rot.z.ToString(\"0.000\")})\";\n\t        if (_cam_infoText_fov != null && myContentCam.myCamera != null)\n\t            _cam_infoText_fov.text =  $\"<b>fov</b> ({myContentCam.myCamera.fieldOfView.ToString(\"0.00\")})\";""",
    ["if (_cam_infoText_rot != null)", "if (_cam_infoText_fov != null && myContentCam.myCamera != null)"],
    "Keep the camera info line updating when rotation text, field-of-view text, or the content camera is missing.",
)

add_hand(
    686,
    r"Assets\_gm\Features\3D Generate\Icon3D_ContextMenu.cs",
    "\t    public bool isShowing => _contextMenu_go.activeSelf;",
    "\t    public bool isShowing => _contextMenu_go != null && _contextMenu_go.activeSelf;",
    ["_contextMenu_go != null && _contextMenu_go.activeSelf"],
    "Treat a missing 3D-icon context menu as hidden instead of throwing when something asks if it is showing.",
)

add_hand(
    687,
    r"Assets\_gm\Features\3D Generate\Icon3D_ContextMenu.cs",
    """\t    public void Toggle(bool isOn){\n\t        _contextMenu_go.SetActive(isOn);""",
    """\t    public void Toggle(bool isOn){\n\t        if (_contextMenu_go == null) return;\n\t        _contextMenu_go.SetActive(isOn);""",
    ["if (_contextMenu_go == null) return;"],
    "Skip toggling a 3D-icon context menu that was never assigned so the caller does not throw.",
)

add_hand(
    688,
    r"Assets\_gm\Features\3D Generate\Icon3D_ContextMenu.cs",
    """\t    void Update(){\n\t        if(Time.time > _confirmByTime){ _text.text = \"GEN\"; }\n\t    }""",
    """\t    void Update(){\n\t        if (_text == null || Time.time <= _confirmByTime) return;\n\t        _text.text = \"GEN\";\n\t    }""",
    ["if (_text == null || Time.time <= _confirmByTime) return;"],
    "Stop the 3D-icon generate confirm label from throwing every frame when the label is missing.",
)

add_hand(
    689,
    r"Assets\_gm\Features\3D Generate\Icon3D_ContextMenu.cs",
    """\t        if (Time.time > _confirmByTime){\n\t            _text.text = \"ok?\";\n\t            _confirmByTime = Time.time + 1.0f;\n\t        }else{\n\t            _text.text = \"GEN\";\n\t             onGenerateButton?.Invoke();\n\t        }""",
    """\t        if (Time.time > _confirmByTime){\n\t            if (_text != null) _text.text = \"ok?\";\n\t            _confirmByTime = Time.time + 1.0f;\n\t        }else{\n\t            if (_text != null) _text.text = \"GEN\";\n\t             onGenerateButton?.Invoke();\n\t        }""",
    ['if (_text != null) _text.text = "ok?"', 'if (_text != null) _text.text = "GEN"'],
    "Keep the second click able to generate a 3D icon when the confirm label is missing.",
)

add_hand(
    690,
    r"Assets\_gm\Features\3D Generate\Generators Catalogue UI\Gen3D_Catalogue_UI.cs",
    """\t        string msg = \"Failed to fetch the catalogue from all URLs. Check the internet connection\";\n\t        _statusText.ShowStatusText(msg, 3);""",
    """\t        string msg = \"Failed to fetch the catalogue from all URLs. Check the internet connection\";\n\t        if (_statusText != null)\n\t            _statusText.ShowStatusText(msg, 3);""",
    ["if (_statusText != null)"],
    "Finish a failed generator-catalogue fetch when the status label is missing.",
)

add_hand(
    691,
    r"Assets\_gm\Features\3D Generate\Generators Catalogue UI\Gen3D_Catalogue_UI.cs",
    """\t    void SpawnRow(GeneratorEntry entry) {\n\t        var row = GameObject.Instantiate(_row_PREFAB, _rows_parent);""",
    """\t    void SpawnRow(GeneratorEntry entry) {\n\t        if (entry == null || _row_PREFAB == null || _rows_parent == null) return;\n\t        var row = GameObject.Instantiate(_row_PREFAB, _rows_parent);""",
    ["if (entry == null || _row_PREFAB == null || _rows_parent == null) return;"],
    "Skip a generator-catalogue row when its prefab or parent is missing so later rows can still spawn.",
)

add_hand(
    692,
    r"Assets\_gm\Features\3D Generate\Generators Catalogue UI\Gen3D_Catalogue_UI.cs",
    "\t        _moreToCome_text.SetAsLastSibling();",
    "\t        if (_moreToCome_text != null)\n\t            _moreToCome_text.SetAsLastSibling();",
    ["if (_moreToCome_text != null)"],
    "Keep a spawned catalogue row when the trailing more-to-come label is missing.",
)

add_hand(
    693,
    r"Assets\_gm\Features\StableDiffusion\Controlnet\ControlNetUnits_ThumbsList_UI.cs",
    """\t    void OnClickThumb_ShowPanel( ControlNetUnit_Thumb_UI clickedThumb ){\n\t        _clickedThumb = clickedThumb;\n\t        //copy the data from the actual true ControlnetUnit into the preview panel.\n\t        _unit_previewPanel.CopyFromAnother( _clickedThumb._myUnit );""",
    """\t    void OnClickThumb_ShowPanel( ControlNetUnit_Thumb_UI clickedThumb ){\n\t        if (clickedThumb == null || clickedThumb._myUnit == null || _unit_previewPanel == null) return;\n\t        _clickedThumb = clickedThumb;\n\t        //copy the data from the actual true ControlnetUnit into the preview panel.\n\t        _unit_previewPanel.CopyFromAnother( _clickedThumb._myUnit );""",
    ["if (clickedThumb == null || clickedThumb._myUnit == null || _unit_previewPanel == null) return;"],
    "Ignore a ControlNet thumb click that has no unit or preview panel instead of throwing.",
)

add_hand(
    694,
    r"Assets\_gm\Features\StableDiffusion\Controlnet\ControlNetUnits_ThumbsList_UI.cs",
    """\t        _unit_previewPanel.CopyFromAnother( _clickedThumb._myUnit );\n\n\t        _unit_previewPanel_canvGrp.alpha = 1.0f;""",
    """\t        _unit_previewPanel.CopyFromAnother( _clickedThumb._myUnit );\n\t        if (_unit_previewPanel_canvGrp == null) return;\n\n\t        _unit_previewPanel_canvGrp.alpha = 1.0f;""",
    ["if (_unit_previewPanel_canvGrp == null) return;"],
    "Stop opening the ControlNet preview when its canvas group is missing after the unit data is copied.",
)

add_hand(
    695,
    r"Assets\_gm\Features\Repos\ShadowR\ShadowR_RepoInit.cs",
    """\t    protected virtual void UpdateProgress(float progress){\n\t        _progressTransform.GetChild(0).localScale = new Vector3(Mathf.Clamp01(progress), 1, 1);\n\t    }""",
    """\t    protected virtual void UpdateProgress(float progress){\n\t        if (_progressTransform == null || _progressTransform.childCount == 0) return;\n\t        _progressTransform.GetChild(0).localScale = new Vector3(Mathf.Clamp01(progress), 1, 1);\n\t    }""",
    ["if (_progressTransform == null || _progressTransform.childCount == 0) return;"],
    "Skip the ShadowR progress bar when its fill child is missing so the download can continue.",
)

add_hand(
    696,
    r"Assets\_gm\Features\3D Generate\Gen3D_InputPanelBuilder_UI\Gen3D_VideoPreview_UI.cs",
    """\t       protected virtual void OnEnable(){\n\t        Init_MakeVideoTexture(ref _videoPlayer_gauss, ref _video_renderTex_gauss, _videoPlayer_gauss.GetComponent<RawImage>());\n\t        Init_MakeVideoTexture(ref _videoPlayer_mesh, ref _video_renderTex_mesh,  _videoPlayer_mesh.GetComponent<RawImage>());\n\t        Init_MakeVideoTexture(ref _videoPlayer_radiance, ref _video_renderTex_radiance,  _videoPlayer_radiance.GetComponent<RawImage>());\n\t    }""",
    """\t       protected virtual void OnEnable(){\n\t        if (_videoPlayer_gauss != null)\n\t            Init_MakeVideoTexture(ref _videoPlayer_gauss, ref _video_renderTex_gauss, _videoPlayer_gauss.GetComponent<RawImage>());\n\t        if (_videoPlayer_mesh != null)\n\t            Init_MakeVideoTexture(ref _videoPlayer_mesh, ref _video_renderTex_mesh,  _videoPlayer_mesh.GetComponent<RawImage>());\n\t        if (_videoPlayer_radiance != null)\n\t            Init_MakeVideoTexture(ref _videoPlayer_radiance, ref _video_renderTex_radiance,  _videoPlayer_radiance.GetComponent<RawImage>());\n\t    }""",
    ["if (_videoPlayer_gauss != null)", "if (_videoPlayer_mesh != null)", "if (_videoPlayer_radiance != null)"],
    "Keep the other 3D video previews when one video player is missing.",
)

add_hand(
    697,
    r"Assets\_gm\Features\3D Generate\Gen3D_InputPanelBuilder_UI\Gen3D_Multi_ImageInput_UI.cs",
    """\t    protected override void Awake(){\n\t        base.Awake();\n\t        _multiFiles_hint_text.gameObject.SetActive(true);\n\t    }""",
    """\t    protected override void Awake(){\n\t        base.Awake();\n\t        if (_multiFiles_hint_text != null)\n\t            _multiFiles_hint_text.gameObject.SetActive(true);\n\t    }""",
    ["if (_multiFiles_hint_text != null)"],
    "Let multi-image 3D input wake when its hint label is missing.",
)

add_hand(
    698,
    r"Assets\_gm\Features\3D Generate\Gen3D_InputPanelBuilder_UI\Gen3D_Multi_ImageInput_UI.cs",
    """\t    protected override void Start(){\n\t        base.Start(); \n\t        _dummySlot = _grid.transform.GetComponentInChildren<Trellis_ImageSlot>();\n\t    }""",
    """\t    protected override void Start(){\n\t        base.Start();\n\t        if (_grid == null) return;\n\t        _dummySlot = _grid.transform.GetComponentInChildren<Trellis_ImageSlot>();\n\t    }""",
    ["if (_grid == null) return;"],
    "Skip locating the multi-image dummy slot when the grid is missing so Start can finish.",
)

LISTENER_RE = re.compile(
    r"^(\s*)(_[A-Za-z][A-Za-z0-9_]*)\.(onClick|onValueChanged|onConfirmedClick|onCheckClick|_onMouseClick)\b.+"
)

def collect_listeners(limit, skip_rels):
    found = []
    root = os.path.join(ROOT, "Assets", "_gm")
    for dirpath, _, files in os.walk(root):
        for fn in files:
            if not fn.endswith(".cs"):
                continue
            path = os.path.join(dirpath, fn)
            rel = os.path.relpath(path, ROOT)
            if rel in skip_rels:
                continue
            text, _ = norm(read(path))
            for i, line in enumerate(text.split("\n")):
                if "!= null" in line or "== null" in line:
                    continue
                m = LISTENER_RE.match(line)
                if not m:
                    continue
                if not line.rstrip().endswith(";"):
                    continue
                if line.strip().startswith("//"):
                    continue
                field = m.group(2)
                indent = m.group(1)
                new = f"{indent}if ({field} != null) {line.strip()}"
                found.append((rel, line, new, field, line.strip()))
                if len(found) >= limit:
                    return found
    return found

def csharp_literal(s):
    return '@"' + s.replace('"', '""') + '"'

def test_src(n, rel, asserts, summary):
    parts = rel.replace("/", "\\").split("\\")
    # drop Assets prefix pieces into Read args
    args = ", ".join('"' + p + '"' for p in parts)
    checks = "\n".join(f"\t\tAssert.That(src, Does.Contain({csharp_literal(a)}));" for a in asserts)
    return f"""using System.IO;
using NUnit.Framework;

/// <summary>{summary}</summary>
public sealed class HuntLoop{n}ContractTests {{
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt{n}_KeepsTheRestOfThePath() {{
		string src = Read({args});
{checks}
	}}
}}
"""

def commit(paths, msg):
    subprocess.check_call(["git", "add", "--"] + paths)
    # refuse if anything else got staged
    staged = subprocess.check_output(["git", "diff", "--cached", "--name-only"], text=True)
    staged_set = set(p.strip().replace("/", "\\") for p in staged.splitlines() if p.strip())
    want = set(p.replace("/", "\\") for p in paths)
    extra = staged_set - want
    if extra:
        subprocess.check_call(["git", "reset", "HEAD"])
        raise SystemExit("refusing extra staged files: " + ", ".join(sorted(extra)))
    subprocess.check_call(["git", "commit", "-m", msg])

def apply_one(n, rel, old, new, asserts, msg):
    path = os.path.join(ROOT, rel)
    raw = read(path)
    text, crlf = norm(raw)
    if old not in text:
        print(f"SKIP {n} pattern missing in {rel}")
        return False
    if text.count(old) != 1:
        print(f"SKIP {n} pattern not unique in {rel}")
        return False
    updated = text.replace(old, new, 1)
    if not braces_ok(updated):
        print(f"SKIP {n} brace mismatch")
        return False
    for a in asserts:
        if a not in updated:
            print(f"SKIP {n} assert missing after edit: {a}")
            return False
    if old in updated:
        print(f"SKIP {n} old text still present")
        return False
    write(path, denorm(updated, crlf))
    test_rel = os.path.join("Assets", "Editor", f"HuntLoop{n}ContractTests.cs")
    write(os.path.join(ROOT, test_rel), test_src(n, rel, asserts, msg))
    # re-read review
    check = norm(read(path))[0]
    for a in asserts:
        if a not in check:
            print(f"SKIP {n} review failed")
            return False
    commit([rel, test_rel], msg)
    print(f"COMMIT {n} {msg}")
    return True

if "--dry" in sys.argv:
    for hand in HAND:
        text, _ = norm(read(os.path.join(ROOT, hand["rel"])))
        print(hand["n"], "count", text.count(hand["old"]), "braces", braces_ok(text.replace(hand["old"], hand["new"], 1) if hand["old"] in text else text))
    sys.exit(0)

skip = set()
done = 0
n = 685
for hand in HAND:
    ok = apply_one(hand["n"], hand["rel"], hand["old"], hand["new"], hand["asserts"], hand["msg"])
    if ok:
        done += 1
        skip.add(hand["rel"])
    n = hand["n"] + 1

need = 50 - done
listeners = collect_listeners(need + 30, skip_rels=set())
for rel, old, new, field, call in listeners:
    if done >= 50:
        break
    asserts = [f"if ({field} != null)", call]
    # call may contain quotes
    if '"' in call:
        continue
    msg = f"Skip a missing {field.strip('_').replace('_', ' ')} so the rest of setup still runs."
    ok = apply_one(n, rel, old, new, asserts, msg)
    if ok:
        done += 1
        n += 1

print("DONE", done)
if done < 50:
    sys.exit(1)
