var hub = spz.StableDiffusion_Hub.instance;
string s = "hub=" + (hub != null);
try {
    var list = spz.Art2D_IconsUI_List.instance;
    s += " artList=" + (list != null);
} catch { s += " artList=?"; }
try {
    var status = spz.Viewport_StatusText.instance;
    s += " status=" + (status != null ? "yes" : "no");
} catch {}
return s + " gen=" + (hub != null && hub._generating);
