var sb = new System.Text.StringBuilder();
try {
    var models = spz.SD_InputPanel_UI.instance != null ? spz.SD_InputPanel_UI.instance.models : null;
    string ckpt = models != null ? models.selectedModel_name : "(no models)";
    sb.Append("ckpt=").Append(ckpt ?? "null");
    sb.Append(" flux1=").Append(spz.SD_OptionsPacket.CheckpointLooksFlux1(ckpt));
    sb.Append(" klein=").Append(spz.SD_OptionsPacket.CheckpointNeedsKleinModules(ckpt));
} catch (System.Exception e) { sb.Append("ckptEX=").Append(e.GetType().Name); }

try {
    sb.Append(" | webui=").Append(spz.Connection_MGR.is_sd_connected);
    sb.Append(" cloud=").Append(spz.Connection_MGR.is_cloud_inference);
} catch (System.Exception e) { sb.Append(" | webuiEX=").Append(e.Message); }

try {
    var hub = spz.StableDiffusion_Hub.instance;
    sb.Append(" | hub=").Append(hub != null);
    sb.Append(" gen=").Append(hub != null && hub._generating);
} catch (System.Exception e) { sb.Append(" | hubEX=").Append(e.Message); }

try {
    var mh = spz.ModelsHandler_3D.instance;
    int n = mh != null && mh.meshes != null ? mh.meshes.Count : 0;
    int sel = mh != null && mh.selectedMeshes != null ? mh.selectedMeshes.Count : 0;
    sb.Append(" | meshes=").Append(n).Append(" sel=").Append(sel);
} catch { sb.Append(" | meshes=?"); }

try {
    var cn = spz.SD_ControlNetsList_UI.instance;
    if (cn == null) { sb.Append(" | cn=null"); }
    else {
        int armed = cn.TryEnsureFlux1UnionDepthUnitArmed();
        sb.Append(" | armed=").Append(armed);
        var rows = cn.CollectLiveUnitWirePreview();
        sb.Append(" units=").Append(rows.Count);
        for (int i = 0; i < rows.Count; i++) {
            var r = rows[i];
            sb.Append(" [").Append(r["unit"]).Append(" act=").Append(r["activated"]);
            sb.Append(" model=").Append(r["model"]);
            sb.Append(" what=").Append(r["what_to_send"]);
            sb.Append(" fam=").Append(r["family"]);
            sb.Append(" mod=").Append(r["module"]);
            sb.Append(" tf=").Append(r["type_filter"]);
            sb.Append(" send=").Append(r["would_send"]).Append("]");
        }
    }
} catch (System.Exception e) { sb.Append(" | cnEX=").Append(e); }

try {
    var cams = spz.UserCameras_MGR.instance != null ? spz.UserCameras_MGR.instance.camTextures : null;
    sb.Append(" | camTex=").Append(cams != null);
    if (cams != null) {
        spz.Update_callbacks_MGR.content_depthRender?.Invoke();
        var d = cams.GetDisposable_DepthTexture();
        if (d == null) sb.Append(" depth=null");
        else {
            sb.Append(" depth=").Append(d.width).Append("x").Append(d.height);
            UnityEngine.Object.Destroy(d);
        }
    }
} catch (System.Exception e) { sb.Append(" | depthEX=").Append(e.GetType().Name); }

return sb.ToString();
