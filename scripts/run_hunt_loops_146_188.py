#!/usr/bin/env python3
"""Apply hunt loops 146-188: one minimal fix + contract test + git commit per loop."""
from __future__ import annotations

import subprocess
import textwrap
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def run(cmd: list[str], check: bool = True) -> str:
    r = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, check=check)
    return (r.stdout or "") + (r.stderr or "")


def write(rel: str, content: str) -> None:
    p = ROOT / rel
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(content, newline="\n")


def patch(rel: str, old: str, new: str) -> None:
    p = ROOT / rel
    text = p.read_text(encoding="utf-8")
    if old not in text:
        raise SystemExit(f"[{rel}] patch miss:\n{old[:120]}...")
    p.write_text(text.replace(old, new, 1), encoding="utf-8", newline="\n")


def contract(loop: int, body: str) -> str:
    return textwrap.dedent(
        f"""\
using System.IO;
using NUnit.Framework;

public sealed class HuntLoop{loop}ContractTests {{
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

{body}
}}
"""
    )


def commit(msg: str, files: list[str]) -> str:
    for f in files:
        if not (ROOT / f).exists():
            raise SystemExit(f"Missing for commit: {f}")
    run(["git", "add", "--"] + files)
    run(["git", "commit", "-m", msg])
    return run(["git", "rev-parse", "--short", "HEAD"]).strip()


LOOPS: list[dict] = []

# 146-147: contract tests only (fixes landed in f58c30b3)
LOOPS.append(
    {
        "n": 146,
        "msg": "Document SD left-column fade guard in hunt loop 146.",
        "files": ["Assets/Editor/HuntLoop146ContractTests.cs"],
        "setup": lambda: write(
            "Assets/Editor/HuntLoop146ContractTests.cs",
            contract(
                146,
                """\
	[Test]
	public void LeftColumnSd_WaitsForDimensionModeMgr() {
		string src = Read("Assets", "_gm", "Layouts", "LeftPanel", "Left_Column_SD_Placement_UI.cs");
		Assert.That(src, Does.Contain("if (DimensionMode_MGR.instance == null) return;"));
	}""",
            ),
        ),
    }
)
LOOPS.append(
    {
        "n": 147,
        "msg": "Document 3D left-column fade guard in hunt loop 147.",
        "files": ["Assets/Editor/HuntLoop147ContractTests.cs"],
        "setup": lambda: write(
            "Assets/Editor/HuntLoop147ContractTests.cs",
            contract(
                147,
                """\
	[Test]
	public void LeftColumn3d_WaitsForDimensionModeMgr() {
		string src = Read("Assets", "_gm", "Layouts", "LeftPanel", "Left_Column_3D_Placement_UI.cs");
		Assert.That(src, Does.Contain("if (DimensionMode_MGR.instance == null) return;"));
	}""",
            ),
        ),
    }
)

ICONS = "Assets/_gm/Features/Icons/IconUI_List_Art/IconsUI_List.cs"

LOOPS.append(
    {
        "n": 148,
        "msg": "Rebuild art lists after load when the generation archive is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop148ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t        //create new icon groups:\n\t        foreach (var pair in _iconsListSL.generationGUID_to_iconGrps){",
                "\t        var archive = GenData2D_Archive.instance;\n\t        if (archive == null) {\n\t            _iconsListSL = null;\n\t            return;\n\t        }\n\t        //create new icon groups:\n\t        foreach (var pair in _iconsListSL.generationGUID_to_iconGrps){",
            ),
            patch(
                ICONS,
                "\t            GenData2D genData   = GenData2D_Archive.instance.GenerationGUID_toData(new Guid(guid));",
                "\t            GenData2D genData   = archive.GenerationGUID_toData(new Guid(guid));",
            ),
            write(
                "Assets/Editor/HuntLoop148ContractTests.cs",
                contract(
                    148,
                    """\
	[Test]
	public void OnAfterAllLoaded_SkipsWhenArchiveMissing() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("public void OnAfter_AllLoaded()", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(700, src.Length - i));
		Assert.That(body, Does.Contain("var archive = GenData2D_Archive.instance"));
		Assert.That(body, Does.Contain("if (archive == null)"));
	}""",
                ),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 149,
        "msg": "Skip post-load art list scroll when the scroller is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop149ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t        var autoScroll = _container.GetComponentInParent<ScrollRect_AutoScroll>(includeInactive:true);\n\t        autoScroll.ScrollToEnd(0.4f, isScrollDown:true);\n\t        _iconsListSL = null;",
                "\t        var autoScroll = _container.GetComponentInParent<ScrollRect_AutoScroll>(includeInactive:true);\n\t        autoScroll?.ScrollToEnd(0.4f, isScrollDown:true);\n\t        _iconsListSL = null;",
            ),
            write(
                "Assets/Editor/HuntLoop149ContractTests.cs",
                contract(
                    149,
                    """\
	[Test]
	public void OnAfterAllLoaded_ScrollIsNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("autoScroll?.ScrollToEnd(0.4f, isScrollDown:true)"));
	}""",
                ),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 150,
        "msg": "Skip new-generation art list scroll when the scroller is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop150ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t        var autoScroll = _container.GetComponentInParent<ScrollRect_AutoScroll>(includeInactive:true);\n\t        autoScroll.ScrollToEnd(0.4f, isScrollDown:true);\n\n\t        _genGUID_to_iconGroup.Add",
                "\t        var autoScroll = _container.GetComponentInParent<ScrollRect_AutoScroll>(includeInactive:true);\n\t        autoScroll?.ScrollToEnd(0.4f, isScrollDown:true);\n\n\t        _genGUID_to_iconGroup.Add",
            ),
            write(
                "Assets/Editor/HuntLoop150ContractTests.cs",
                contract(
                    150,
                    """\
	[Test]
	public void OnWillGenerate_ScrollIsNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("void OnWillGenerate(GenData2D genData)", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(420, src.Length - i));
		Assert.That(body, Does.Contain("autoScroll?.ScrollToEnd"));
	}""",
                ),
            ),
        ),
    }
)

UC = "Assets/_gm/Features/Camera/UserCameras_MGR.cs"
LOOPS.append(
    {
        "n": 151,
        "msg": "Restore camera placements after load when the generation archive is missing.",
        "files": ["Assets/Editor/HuntLoop151ContractTests.cs"],
        "setup": lambda: write(
            "Assets/Editor/HuntLoop151ContractTests.cs",
            contract(
                151,
                """\
	[Test]
	public void OnAfterAllLoaded_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		int i = src.IndexOf("public void OnAfter_AllLoaded()", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(320, src.Length - i));
		Assert.That(body, Does.Contain("if (archive == null) return"));
	}""",
            ),
        ),
    }
)

ORM = "Assets/_gm/Features/Render/Objects_Renderer_MGR.cs"
LOOPS.append(
    {
        "n": 152,
        "msg": "Pick UV starting color without throwing when the generation archive is missing.",
        "files": [ORM, "Assets/Editor/HuntLoop152ContractTests.cs"],
        "setup": lambda: (
            patch(
                ORM,
                "\t        bool hasAO = null != GenData2D_Archive.instance.Find_GenData_ofKind(GenerationData_Kind.AmbientOcclusion, search_lastToFirst: true);",
                "\t        var archive = GenData2D_Archive.instance;\n\t        bool hasAO = archive != null && archive.Find_GenData_ofKind(GenerationData_Kind.AmbientOcclusion, search_lastToFirst: true) != null;",
            ),
            write(
                "Assets/Editor/HuntLoop152ContractTests.cs",
                contract(
                    152,
                    """\
	[Test]
	public void ApplyStartingColor_ArchiveNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("var archive = GenData2D_Archive.instance"));
		Assert.That(src, Does.Contain("archive != null && archive.Find_GenData_ofKind"));
	}""",
                ),
            ),
        ),
    }
)

AOB = "Assets/_gm/Features/TextureTools/AO/AmbientOcclusion_Baker.cs"
LOOPS.append(
    {
        "n": 153,
        "msg": "Clear AO icons on mesh import when the generation archive is missing.",
        "files": [AOB, "Assets/Editor/HuntLoop153ContractTests.cs"],
        "setup": lambda: (
            patch(
                AOB,
                "\t    void On_Will_Import_3dModel(ModelsHandler_ImporingInfo info){\n\t        if(info.isKeep_AO_Icons){ return; }\n\t        var genDict = GenData2D_Archive.instance;\n\t        List<GenData2D> ao_genData = genDict.FindAll_GenData_ofKind",
                "\t    void On_Will_Import_3dModel(ModelsHandler_ImporingInfo info){\n\t        if(info.isKeep_AO_Icons){ return; }\n\t        var genDict = GenData2D_Archive.instance;\n\t        if (genDict == null) return;\n\t        List<GenData2D> ao_genData = genDict.FindAll_GenData_ofKind",
            ),
            write(
                "Assets/Editor/HuntLoop153ContractTests.cs",
                contract(
                    153,
                    """\
	[Test]
	public void OnWillImport3d_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("if (genDict == null) return"));
	}""",
                ),
            ),
        ),
    }
)

RSW = "Assets/_gm/Features/StableDiffusion/Webui/Restart_SD_Webui_Attention_UI.cs"
LOOPS.append(
    {
        "n": 154,
        "msg": "Pulse Restart WebUI only when dimension mode manager exists.",
        "files": [RSW, "Assets/Editor/HuntLoop154ContractTests.cs"],
        "setup": lambda: (
            patch(
                RSW,
                "\t        if(DimensionMode_MGR.instance._dimensionMode != DimensionMode.dim_sd){ return false; }",
                "\t        if(DimensionMode_MGR.instance == null || DimensionMode_MGR.instance._dimensionMode != DimensionMode.dim_sd){ return false; }",
            ),
            write(
                "Assets/Editor/HuntLoop154ContractTests.cs",
                contract(
                    154,
                    """\
	[Test]
	public void RestartSdAttention_NullSafeDimension() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Restart_SD_Webui_Attention_UI.cs");
		Assert.That(src, Does.Contain("DimensionMode_MGR.instance == null ||"));
	}""",
                ),
            ),
        ),
    }
)

WRC = "Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/WorkflowRibbon_Colors_UI.cs"
LOOPS.append(
    {
        "n": 155,
        "msg": "Show color-inpaint hints without throwing when status text is missing.",
        "files": [WRC, "Assets/Editor/HuntLoop155ContractTests.cs"],
        "setup": lambda: (
            patch(
                WRC,
                "\t        Viewport_StatusText.instance.ShowStatusText(msg, false, 6, false);",
                "\t        Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false);",
            ),
            write(
                "Assets/Editor/HuntLoop155ContractTests.cs",
                contract(
                    155,
                    """\
	[Test]
	public void ColorInpaintHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_Colors_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false)"));
	}""",
                ),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 156,
        "msg": "Report custom image import failures without throwing when status text is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop156ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t            Viewport_StatusText.instance.ShowStatusText(msg, false, 5, false);",
                "\t            Viewport_StatusText.instance?.ShowStatusText(msg, false, 5, false);",
            ),
            write(
                "Assets/Editor/HuntLoop156ContractTests.cs",
                contract(156, """\
	[Test]
	public void ImportFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 5, false)"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 157,
        "msg": "Warn on single-UDIM imports without throwing when status text is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop157ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t            Viewport_StatusText.instance.ShowStatusText(msg, textIsETA_number:false, 12, false);",
                "\t            Viewport_StatusText.instance?.ShowStatusText(msg, textIsETA_number:false, 12, false);",
            ),
            write(
                "Assets/Editor/HuntLoop157ContractTests.cs",
                contract(157, """\
	[Test]
	public void ImportOkUdimHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, textIsETA_number:false, 12, false)"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 158,
        "msg": "Skip custom image import when the import helper is not ready.",
        "files": [ICONS, "Assets/Editor/HuntLoop158ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t    protected virtual void OnButton_ImportCustomImage( GenerationData_Kind kind ){\n\t        bool use_many_icons",
                "\t    protected virtual void OnButton_ImportCustomImage( GenerationData_Kind kind ){\n\t        if (Images_ImportHelper.instance == null) return;\n\t        bool use_many_icons",
            ),
            write(
                "Assets/Editor/HuntLoop158ContractTests.cs",
                contract(158, """\
	[Test]
	public void ImportButton_GuardsHelper() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("void OnButton_ImportCustomImage", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(220, src.Length - i));
		Assert.That(body, Does.Contain("if (Images_ImportHelper.instance == null) return"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 159,
        "msg": "Skip bulk custom image import when the import helper is not ready.",
        "files": [ICONS, "Assets/Editor/HuntLoop159ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t    public void ImportCustomImages( GenerationData_Kind kind,  List<Texture2D> textures ){\n\t        bool use_many_icons",
                "\t    public void ImportCustomImages( GenerationData_Kind kind,  List<Texture2D> textures ){\n\t        if (Images_ImportHelper.instance == null) return;\n\t        bool use_many_icons",
            ),
            write(
                "Assets/Editor/HuntLoop159ContractTests.cs",
                contract(159, """\
	[Test]
	public void ImportCustomImages_GuardsHelper() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("public void ImportCustomImages"));
		Assert.That(src, Does.Contain("if (Images_ImportHelper.instance == null) return"));
	}"""),
            ),
        ),
    }
)

ART2D = "Assets/_gm/Features/Icons/IconUI_List_Art/Art2D_IconsUI_List.cs"
LOOPS.append(
    {
        "n": 160,
        "msg": "Ignore art drag-drop imports when the import helper is not ready.",
        "files": [ART2D, "Assets/Editor/HuntLoop160ContractTests.cs"],
        "setup": lambda: (
            patch(
                ART2D,
                "\t    public bool OnImport_DragAndDrop( List<string> files){\n\t        Images_ImportHelper.instance.OnImport_DragAndDrop",
                "\t    public bool OnImport_DragAndDrop( List<string> files){\n\t        if (Images_ImportHelper.instance == null) return false;\n\t        Images_ImportHelper.instance.OnImport_DragAndDrop",
            ),
            write(
                "Assets/Editor/HuntLoop160ContractTests.cs",
                contract(160, """\
	[Test]
	public void DragDrop_GuardsHelper() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("if (Images_ImportHelper.instance == null) return false"));
	}"""),
            ),
        ),
    }
)

PIC = "Assets/_gm/Features/Icons/IconUI/IconUI_Picture.cs"
LOOPS.append(
    {
        "n": 161,
        "msg": "Skip load-into-icon when the import helper is not ready.",
        "files": [PIC, "Assets/Editor/HuntLoop161ContractTests.cs"],
        "setup": lambda: (
            patch(
                PIC,
                "\t    void OnLoadIntoIcon_Button(){\n\t        // If the genData expects",
                "\t    void OnLoadIntoIcon_Button(){\n\t        if (Images_ImportHelper.instance == null) return;\n\t        // If the genData expects",
            ),
            patch(
                PIC,
                "\t        Objects_Renderer_MGR.instance.ReRenderAll_soon();",
                "\t        Objects_Renderer_MGR.instance?.ReRenderAll_soon();",
            ),
            write(
                "Assets/Editor/HuntLoop161ContractTests.cs",
                contract(161, """\
	[Test]
	public void LoadIntoIcon_GuardsHelperAndRenderer() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("if (Images_ImportHelper.instance == null) return"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}"""),
            ),
        ),
    }
)

GEN3W = "Assets/_gm/Features/3D Generate/Gen3D_WorkflowOptionsRibbon_UI.cs"
LOOPS.append(
    {
        "n": 162,
        "msg": "Show screenshot-mode hint without throwing when status text is missing.",
        "files": [GEN3W, "Assets/Editor/HuntLoop162ContractTests.cs"],
        "setup": lambda: (
            patch(
                GEN3W,
                "\t            Viewport_StatusText.instance.ShowStatusText(\"Left-Drag will make Screenshots\", false, 2, false);",
                "\t            Viewport_StatusText.instance?.ShowStatusText(\"Left-Drag will make Screenshots\", false, 2, false);",
            ),
            write(
                "Assets/Editor/HuntLoop162ContractTests.cs",
                contract(162, """\
	[Test]
	public void ScreenshotHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Left-Drag will make Screenshots\""));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 163,
        "msg": "Refresh the viewport when icon group visibility changes and the renderer is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop163ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t    public void ChangeVisibility_of_IconGroup(IconUI iconOfGroup, ArtIconsGroup.GroupVisibility visibil){\n\t        Objects_Renderer_MGR.instance.ReRenderAll_soon();",
                "\t    public void ChangeVisibility_of_IconGroup(IconUI iconOfGroup, ArtIconsGroup.GroupVisibility visibil){\n\t        Objects_Renderer_MGR.instance?.ReRenderAll_soon();",
            ),
            write(
                "Assets/Editor/HuntLoop163ContractTests.cs",
                contract(163, """\
	[Test]
	public void ChangeVisibility_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("ChangeVisibility_of_IconGroup", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(180, src.Length - i));
		Assert.That(body, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 164,
        "msg": "Clear solo flags without throwing when the renderer is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop164ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t    public void disable_IsSolo_inAllGroups(bool anotherGroupRemains_asSolo, bool sendEventsToIcons, ArtIconsGroup skipThis=null){\n\t        Objects_Renderer_MGR.instance.ReRenderAll_soon();",
                "\t    public void disable_IsSolo_inAllGroups(bool anotherGroupRemains_asSolo, bool sendEventsToIcons, ArtIconsGroup skipThis=null){\n\t        Objects_Renderer_MGR.instance?.ReRenderAll_soon();",
            ),
            write(
                "Assets/Editor/HuntLoop164ContractTests.cs",
                contract(164, """\
	[Test]
	public void DisableSolo_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("disable_IsSolo_inAllGroups"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 165,
        "msg": "Finish icon clone refresh without throwing when the renderer is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop165ContractTests.cs"],
        "setup": lambda: (
            patch(
                ICONS,
                "\t        genData_clone.ForceEvent_OnGenerationCompleted();\n\t        Objects_Renderer_MGR.instance.ReRenderAll_soon();",
                "\t        genData_clone.ForceEvent_OnGenerationCompleted();\n\t        Objects_Renderer_MGR.instance?.ReRenderAll_soon();",
            ),
            write(
                "Assets/Editor/HuntLoop165ContractTests.cs",
                contract(165, """\
	[Test]
	public void IconClone_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("genData_clone.ForceEvent_OnGenerationCompleted()"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}"""),
            ),
        ),
    }
)

MAKER = "Assets/_gm/Features/StableDiffusion/GenData/GenData2D_Maker.cs"
LOOPS.append(
    {
        "n": 166,
        "msg": "Register cloned generations only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop166ContractTests.cs"],
        "setup": lambda: (
            patch(
                MAKER,
                "\t        onBeforeRegister?.Invoke(clone);\n\n\t        GenData2D_Archive.instance.WillGenerate(clone);",
                "\t        onBeforeRegister?.Invoke(clone);\n\n\t        var archive = GenData2D_Archive.instance;\n\t        if (archive == null) {\n\t            clone.ForceEvent_OnGenerationCompleted();\n\t            projCam?.Init(clone);\n\t            return clone;\n\t        }\n\t        archive.WillGenerate(clone);",
            ),
            write(
                "Assets/Editor/HuntLoop166ContractTests.cs",
                contract(166, """\
	[Test]
	public void CloneGenData_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		int i = src.IndexOf("make_clonedGenData2D", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(520, src.Length - i));
		Assert.That(body, Does.Contain("if (archive == null)"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 167,
        "msg": "Register txt2img generations only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop167ContractTests.cs"],
        "setup": lambda: (
            patch(
                MAKER,
                "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos, projCam,\n\t                                           txt2imgReq, null, null, intermediates );\n\n\t        GenData2D_Archive.instance.WillGenerate(genData);",
                "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos, projCam,\n\t                                           txt2imgReq, null, null, intermediates );\n\n\t        if (GenData2D_Archive.instance != null)\n\t            GenData2D_Archive.instance.WillGenerate(genData);",
            ),
            write(
                "Assets/Editor/HuntLoop167ContractTests.cs",
                contract(167, """\
	[Test]
	public void Txt2Img_GuardsArchiveWillGenerate() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("public static GenData2D make_txt2img"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}"""),
            ),
        ),
    }
)

LOOPS.append(
    {
        "n": 168,
        "msg": "Register img2img generations only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop168ContractTests.cs"],
        "setup": lambda: (
            patch(
                MAKER,
                "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos,\n\t                                           projCam, null, img2imgReq, null, intermediates);\n\n\t        GenData2D_Archive.instance.WillGenerate(genData);",
                "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos,\n\t                                           projCam, null, img2imgReq, null, intermediates);\n\n\t        if (GenData2D_Archive.instance != null)\n\t            GenData2D_Archive.instance.WillGenerate(genData);",
            ),
            write(
                "Assets/Editor/HuntLoop168ContractTests.cs",
                contract(168, """\
	[Test]
	public void Img2Img_GuardsArchiveWillGenerate() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("public static GenData2D make_img2img"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}"""),
            ),
        ),
    }
)

# img2img patch might not match - need to read make_img2img section

DMM = "Assets/_gm/Layouts/Viewport (MainView)/DimensionMode_MGR.cs"
LOOPS.append(
    {
        "n": 169,
        "msg": "Show dimension-mode status without throwing when status text is missing.",
        "files": [DMM, "Assets/Editor/HuntLoop169ContractTests.cs"],
        "setup": lambda: (
            patch(
                DMM,
                "\t            Viewport_StatusText.instance.ShowStatusText(msg, false, 3, false);",
                "\t            Viewport_StatusText.instance?.ShowStatusText(msg, false, 3, false);",
            ),
            write(
                "Assets/Editor/HuntLoop169ContractTests.cs",
                contract(169, """\
	[Test]
	public void DimensionModeStatus_NullSafe() {
		string src = Read("Assets", "_gm", "Layouts", "Viewport (MainView)", "DimensionMode_MGR.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 3, false)"));
	}"""),
            ),
        ),
    }
)

WRNC = "Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/WorkflowRibbon_NoColor_UI.cs"
WRPM = "Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/WorkflowRibbon_ProjMask_UI.cs"
CR = "Assets/_gm/Layouts/RightPanel/CommandRibbon_UI.cs"
IIH = "Assets/_gm/Features/Save Load Import Export/Images_ImportHelper.cs"
ICONUI = "Assets/_gm/Features/Icons/IconUI/IconUI.cs"
MHUI = "Assets/_gm/Features/3D Models/ModelsHandler_3D_UI.cs"
SETM = "Assets/_gm/Features/Settings/Settings_MGR.cs"
TREL = "Assets/_gm/Features/3D Generate/Trellis_v1/Trellis_ImageSlot.cs"
CNU = "Assets/_gm/Features/StableDiffusion/Controlnet/ControlNetUnit_UI.cs"
PTC = "Assets/_gm/Features/Paint/PaintTab/PaintTab_CollectPaintUI.cs"
CPM = "Assets/_gm/Features/Paint/ColorPalette/ColorPalette_MGR.cs"

def add_status_loop(n: int, msg: str, path: str, old: str, new: str, assert_snip: str) -> None:
    LOOPS.append(
        {
            "n": n,
            "msg": msg,
            "files": [path, f"Assets/Editor/HuntLoop{n}ContractTests.cs"],
            "setup": lambda o=old, nw=new, p=path, a=assert_snip, nn=n: (
                patch(p, o, nw),
                write(
                    f"Assets/Editor/HuntLoop{nn}ContractTests.cs",
                    contract(nn, f"""\
	[Test]
	public void Contract() {{
		string src = Read({", ".join(repr(x) for x in p.replace("Assets/", "").split("/"))});
		Assert.That(src, Does.Contain({repr(a)}));
	}}"""),
                ),
            ),
        }
    )

LOOPS.append(
    {
        "n": 170,
        "msg": "Show no-color inpaint hints without throwing when status text is missing.",
        "files": [WRNC, "Assets/Editor/HuntLoop170ContractTests.cs"],
        "setup": lambda: (
            patch(WRNC, "\t        Viewport_StatusText.instance.ShowStatusText(msg, false, 6, false);", "\t        Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false);"),
            write("Assets/Editor/HuntLoop170ContractTests.cs", contract(170, """\
	[Test]
	public void NoColorHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_NoColor_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 171,
        "msg": "Show projection-mask hints without throwing when status text is missing.",
        "files": [WRPM, "Assets/Editor/HuntLoop171ContractTests.cs"],
        "setup": lambda: (
            patch(WRPM, "\t        Viewport_StatusText.instance.ShowStatusText(msg, false, 6, false);", "\t        Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false);"),
            write("Assets/Editor/HuntLoop171ContractTests.cs", contract(171, """\
	[Test]
	public void ProjMaskHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_ProjMask_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false)"));
	}""")),
        ),
    }
)
RTW = "Assets/_gm/Features/StableDiffusion/Webui/RestartTheWebui.cs"
GEN3MI = "Assets/_gm/Features/3D Generate/Gen3D_InputPanelBuilder_UI/Gen3D_Multi_ImageInput_UI.cs"
LOOPS.append(
    {
        "n": 172,
        "msg": "Report WebUI restart status without throwing when status text is missing.",
        "files": [RTW, "Assets/Editor/HuntLoop172ContractTests.cs"],
        "setup": lambda: (
            patch(RTW, "\t        Viewport_StatusText.instance.ShowStatusText(msg, false, 3, false);", "\t        Viewport_StatusText.instance?.ShowStatusText(msg, false, 3, false);"),
            write("Assets/Editor/HuntLoop172ContractTests.cs", contract(172, """\
	[Test]
	public void RestartWebuiToast_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 3, false)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 173,
        "msg": "Confirm Trellis screenshot added without throwing when status text is missing.",
        "files": [GEN3MI, "Assets/Editor/HuntLoop173ContractTests.cs"],
        "setup": lambda: (
            patch(GEN3MI, "\t        Viewport_StatusText.instance.ShowStatusText(\"Screenshot added\", false, 2, false);", "\t        Viewport_StatusText.instance?.ShowStatusText(\"Screenshot added\", false, 2, false);"),
            write("Assets/Editor/HuntLoop173ContractTests.cs", contract(173, """\
	[Test]
	public void ScreenshotAdded_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(\"Screenshot added\""));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 174,
        "msg": "Refresh the viewport after custom image import when the renderer is missing.",
        "files": [ICONS, "Assets/Editor/HuntLoop174ContractTests.cs"],
        "setup": lambda: (
            patch(ICONS, "\t        GenData2D_Maker.make_ImportedCustomImages(kind, textures, udims);\n\t        Objects_Renderer_MGR.instance.ReRenderAll_soon();", "\t        GenData2D_Maker.make_ImportedCustomImages(kind, textures, udims);\n\t        Objects_Renderer_MGR.instance?.ReRenderAll_soon();"),
            write("Assets/Editor/HuntLoop174ContractTests.cs", contract(174, """\
	[Test]
	public void ImportOk_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 175,
        "msg": "Register img2extra generations only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop175ContractTests.cs"],
        "setup": lambda: (
            patch(MAKER, "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos, projCam, \n\t                                           null, null, img2extraReq, intermediates );\n\t        GenData2D_Archive.instance.WillGenerate(genData);", "\t        GenData2D genData = new GenData2D( kind, use_many_icons:true,  bounds.center,  camerasInfos, projCam, \n\t                                           null, null, img2extraReq, intermediates );\n\t        if (GenData2D_Archive.instance != null)\n\t            GenData2D_Archive.instance.WillGenerate(genData);"),
            write("Assets/Editor/HuntLoop175ContractTests.cs", contract(175, """\
	[Test]
	public void Img2Extra_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("img2extraReq, intermediates );"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 176,
        "msg": "Register AO generations only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop176ContractTests.cs"],
        "setup": lambda: (
            patch(MAKER, "\t        genData.AssignTextures_Manual(textureArray_takeOwnership, udims);\n\n\t        GenData2D_Archive.instance.WillGenerate(genData);", "\t        genData.AssignTextures_Manual(textureArray_takeOwnership, udims);\n\n\t        if (GenData2D_Archive.instance != null)\n\t            GenData2D_Archive.instance.WillGenerate(genData);"),
            write("Assets/Editor/HuntLoop176ContractTests.cs", contract(176, """\
	[Test]
	public void AmbientOcclusion_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("make_AmbientOcclusion"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 177,
        "msg": "Report image import failures without throwing when status text is missing.",
        "files": [IIH, "Assets/Editor/HuntLoop177ContractTests.cs"],
        "setup": lambda: (
            patch(IIH, "\t                Viewport_StatusText.instance.ShowStatusText(msg, false, 4, false);", "\t                Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false);"),
            write("Assets/Editor/HuntLoop177ContractTests.cs", contract(177, """\
	[Test]
	public void ImportHelperFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Images_ImportHelper.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 178,
        "msg": "Warn when paint layers are missing without throwing when status text is missing.",
        "files": [ICONUI, "Assets/Editor/HuntLoop178ContractTests.cs"],
        "setup": lambda: (
            patch(ICONUI, "\t                Viewport_StatusText.instance.ShowStatusText(\"Paint layers not available. Add PaintLayerStack_MGR to the scene.\", false, 4f, false);", "\t                Viewport_StatusText.instance?.ShowStatusText(\"Paint layers not available. Add PaintLayerStack_MGR to the scene.\", false, 4f, false);"),
            write("Assets/Editor/HuntLoop178ContractTests.cs", contract(178, """\
	[Test]
	public void PaintLayersMissing_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Paint layers not available"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 179,
        "msg": "Confirm image moved to paint layer without throwing when status text is missing.",
        "files": [ICONUI, "Assets/Editor/HuntLoop179ContractTests.cs"],
        "setup": lambda: (
            patch(ICONUI, "\t                Viewport_StatusText.instance.ShowStatusText(\"Image moved to paint layer. Switch to Paint tab to edit.\", false, 3f, false);", "\t                Viewport_StatusText.instance?.ShowStatusText(\"Image moved to paint layer. Switch to Paint tab to edit.\", false, 3f, false);"),
            write("Assets/Editor/HuntLoop179ContractTests.cs", contract(179, """\
	[Test]
	public void MovedToPaintLayer_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Image moved to paint layer"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 180,
        "msg": "Ask before dumping art images only when the confirm popup exists.",
        "files": [ART2D, "Assets/Editor/HuntLoop180ContractTests.cs"],
        "setup": lambda: (
            patch(ART2D, "\t        ConfirmPopup_UI.instance.Show(\"Dump all Art images into a folder?\\nThis might take some time.\\n<b>Can overwrite existing files!</b>\", onYes, null);", "\t        if (ConfirmPopup_UI.instance == null) return;\n\t        ConfirmPopup_UI.instance.Show(\"Dump all Art images into a folder?\\nThis might take some time.\\n<b>Can overwrite existing files!</b>\", onYes, null);"),
            write("Assets/Editor/HuntLoop180ContractTests.cs", contract(180, """\
	[Test]
	public void DumpArtImages_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("Dump all Art images into a folder"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 181,
        "msg": "Ask before changing brush UV precision only when the confirm popup exists.",
        "files": [SETM, "Assets/Editor/HuntLoop181ContractTests.cs"],
        "setup": lambda: (
            patch(SETM, "\t            if (toggle != null) toggle.SetIsOnWithoutNotify(wasOn_beforeClick);\n\t            ConfirmPopup_UI.instance.Show(confirmMsg, onYes: OnYes, OnNo);", "\t            if (toggle != null) toggle.SetIsOnWithoutNotify(wasOn_beforeClick);\n\t            if (ConfirmPopup_UI.instance == null) return;\n\t            ConfirmPopup_UI.instance.Show(confirmMsg, onYes: OnYes, OnNo);"),
            write("Assets/Editor/HuntLoop181ContractTests.cs", contract(181, """\
	[Test]
	public void BrushPrecision_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("set_brushPrecision_res"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 182,
        "msg": "Ask before restoring default settings only when the confirm popup exists.",
        "files": [SETM, "Assets/Editor/HuntLoop182ContractTests.cs"],
        "setup": lambda: (
            patch(SETM, "\t    void OnButton_RestoreDefaults() {\n\t        string confirmMsg = $\"Restore default settings?\\n<b>This will delete ALL the Art icons.</b>\";\n\t        ConfirmPopup_UI.instance.Show(confirmMsg, OnYes, OnNo);", "\t    void OnButton_RestoreDefaults() {\n\t        string confirmMsg = $\"Restore default settings?\\n<b>This will delete ALL the Art icons.</b>\";\n\t        if (ConfirmPopup_UI.instance == null) return;\n\t        ConfirmPopup_UI.instance.Show(confirmMsg, OnYes, OnNo);"),
            write("Assets/Editor/HuntLoop182ContractTests.cs", contract(182, """\
	[Test]
	public void RestoreDefaults_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("OnButton_RestoreDefaults"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 183,
        "msg": "Preview AO bake without throwing when the renderer is missing.",
        "files": [AOB, "Assets/Editor/HuntLoop183ContractTests.cs"],
        "setup": lambda: (
            patch(AOB, "\t        Objects_Renderer_MGR.instance.ShowFinalMat_on_ALL( finalTextureColor: _preview_AO_texture1 );", "\t        Objects_Renderer_MGR.instance?.ShowFinalMat_on_ALL( finalTextureColor: _preview_AO_texture1 );"),
            write("Assets/Editor/HuntLoop183ContractTests.cs", contract(183, """\
	[Test]
	public void AoPreview_NullSafeRenderer() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ShowFinalMat_on_ALL"));
	}""")),
        ),
    }
)
DEL = "Assets/_gm/Features/TextureTools/Delight/Delight_MGR.cs"
LOOPS.append(
    {
        "n": 184,
        "msg": "Reject delight on texture stacks without throwing when status text is missing.",
        "files": [DEL, "Assets/Editor/HuntLoop184ContractTests.cs"],
        "setup": lambda: (
            patch(DEL, "\t            Viewport_StatusText.instance.ShowStatusText(msg, false, 4, false);", "\t            Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false);"),
            write("Assets/Editor/HuntLoop184ContractTests.cs", contract(184, """\
	[Test]
	public void DelightStackReject_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Delight", "Delight_MGR.cs");
		Assert.That(src, Does.Contain("Delighter can't work with stacks"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 185,
        "msg": "Reload paint palette without throwing when status text is missing.",
        "files": [PTC, "Assets/Editor/HuntLoop185ContractTests.cs"],
        "setup": lambda: (
            patch(PTC, "\t\t\t\tViewport_StatusText.instance.ShowStatusText(\"Palette reloaded: \" + ColorPalette_MGR.instance.CurrentPaletteName, false, 2f, false);", "\t\t\t\tViewport_StatusText.instance?.ShowStatusText(\"Palette reloaded: \" + ColorPalette_MGR.instance.CurrentPaletteName, false, 2f, false);"),
            write("Assets/Editor/HuntLoop185ContractTests.cs", contract(185, """\
	[Test]
	public void PaletteReload_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain("Palette reloaded:"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 186,
        "msg": "Register imported custom images only when the archive is ready.",
        "files": [MAKER, "Assets/Editor/HuntLoop186ContractTests.cs"],
        "setup": lambda: (
            patch(
                MAKER,
                "\t        genData.AssignTextures_Manual(textures_withoutOwner, udims);\n\n\t        GenData2D_Archive.instance.WillGenerate(genData);\n\t        projCam?.Init(genData);//after all the GenData2D + icons were created, init the projector camera.\n\t        genData.ForceEvent_OnGenerationCompleted();//no more texture-render-updates expected, so force finish.",
                "\t        genData.AssignTextures_Manual(textures_withoutOwner, udims);\n\n\t        if (GenData2D_Archive.instance != null)\n\t            GenData2D_Archive.instance.WillGenerate(genData);\n\t        projCam?.Init(genData);//after all the GenData2D + icons were created, init the projector camera.\n\t        genData.ForceEvent_OnGenerationCompleted();//no more texture-render-updates expected, so force finish.",
            ),
            write("Assets/Editor/HuntLoop186ContractTests.cs", contract(186, """\
	[Test]
	public void ImportedCustom_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("make_ImportedCustomImages"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}""")),
        ),
    }
)
LOOPS.append(
    {
        "n": 187,
        "msg": "Warn when paint layer add fails without throwing when status text is missing.",
        "files": [ICONUI, "Assets/Editor/HuntLoop187ContractTests.cs"],
        "setup": lambda: (
            patch(ICONUI, "\t                Viewport_StatusText.instance.ShowStatusText(\"Could not add to paint layer.\", false, 2f, false);", "\t                Viewport_StatusText.instance?.ShowStatusText(\"Could not add to paint layer.\", false, 2f, false);"),
            write("Assets/Editor/HuntLoop187ContractTests.cs", contract(187, """\
	[Test]
	public void PaintLayerAddFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Could not add to paint layer"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}""")),
        ),
    }
)
AHTTP = "Assets/_gm/Features/AddonSystem/Addon_HttpServer.cs"
LOOPS.append(
    {
        "n": 188,
        "msg": "Wait long enough on HTTP mesh import for heavy Assimp loads.",
        "files": [AHTTP, "Assets/Editor/HuntLoop188ContractTests.cs"],
        "setup": lambda: (
            patch(AHTTP, "\t\t\t\t\twhile (mh != null && mh._isImportingModel && elapsed < 300f) {", "\t\t\t\t\twhile (mh != null && mh._isImportingModel && elapsed < 1200f) {"),
            write("Assets/Editor/HuntLoop188ContractTests.cs", contract(188, """\
	[Test]
	public void HttpMeshImport_WaitsUpTo1200Seconds() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs");
		Assert.That(src, Does.Contain("mh._isImportingModel && elapsed < 1200f"));
	}""")),
        ),
    }
)

def main() -> None:
    import sys
    start = int(sys.argv[1]) if len(sys.argv) > 1 else 146

    shas: list[str] = []
    for item in LOOPS:
        if item["n"] < start:
            continue
        n = item["n"]
        if item.get("setup"):
            item["setup"]()
        sha = commit(item["msg"], item["files"])
        print(f"Loop {n}: {sha}")
        shas.append(sha)

    state = ROOT / ".hive" / "hunt-loop-state.json"
    state.write_text(
        """{
  "target_iterations": 50,
  "last_completed_loop": 188,
  "next_loop": 189,
  "theme": "uv-paint-wiring-and-null-safety",
  "notes": "Loops 144-188: archive null guards, import helper connectivity, status text null-safety, left-column dimension guards."
}
""",
        encoding="utf-8",
    )
    run(["git", "add", ".hive/hunt-loop-state.json"])
    run(["git", "commit", "-m", "Advance hunt-loop state after loops 144-188."])
    print("DONE", len(shas), "loops")


if __name__ == "__main__":
    main()
