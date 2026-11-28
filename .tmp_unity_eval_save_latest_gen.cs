var arch = spz.GenData2D_Archive.instance;
if (arch == null) return "no archive";
var guid = arch.latestGeneration_GUID;
if (guid == default) return "no latest guid";
var data = arch.GenerationGUID_toData(guid);
if (data == null) return "guid=" + guid + " data=null";
var tref = data.GetTexture_ref0();
var tex = tref != null ? tref.tex2D : null;
string path = "F:/DRIVE_DOWNLOADS/Stable_Projectoz_Dev_Build/StableProjectorz/.tmp_live_flux_cn_result.png";
string extra = "";
if (tex != null) {
    var png = UnityEngine.ImageConversion.EncodeToPNG(tex);
    System.IO.File.WriteAllBytes(path, png);
    extra = " saved=" + png.Length + " " + tex.width + "x" + tex.height;
}
string cn = "no";
var req = data.txt2img_req;
if (req != null && req.alwayson_scripts != null && req.alwayson_scripts.ContainsKey("controlnet"))
    cn = "yes";
return "guid=" + guid + " kind=" + data.kind + " seed=" + data.seed() + " size=" + data.textureSize(false)
    + " cnAlwaysOn=" + cn + extra;
