var hub = spz.StableDiffusion_Hub.instance;
var snap = spz.ControlNetForgeTrace.LastSentSnapshotOrNull();
string wire = "none";
if (snap is System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object>> rows) {
    var sb = new System.Text.StringBuilder();
    for (int i = 0; i < rows.Count; i++) {
        var r = rows[i];
        sb.Append("[").Append(r["model"]).Append(" tf=").Append(r["type_filter"])
          .Append(" mod=").Append(r["module"]).Append(" fam=").Append(r["family"]).Append("]");
    }
    wire = sb.ToString();
}
return "gen=" + (hub != null && hub._generating) + " what=" + (hub != null ? hub._isGeneratingWhat.ToString() : "?")
    + " wire=" + wire;
