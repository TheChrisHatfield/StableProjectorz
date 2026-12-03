string ip; int port;
bool got = spz.Connection_MGR.TryGetSdConnectionEndpoint(out ip, out port);
bool set = spz.Connection_MGR.SetSdConnectionEndpoint("127.0.0.1", 7860);
string ip2; int port2;
spz.Connection_MGR.TryGetSdConnectionEndpoint(out ip2, out port2);
return "before=" + (got ? (ip + ":" + port) : "none")
    + " set=" + set
    + " after=" + ip2 + ":" + port2
    + " connected=" + spz.Connection_MGR.is_sd_connected
    + " api=" + spz.Connection_MGR.A1111_SD_API_URL;
