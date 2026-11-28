spz.ControlNetForgeTrace.ForceEnableForProbe();
var panel = spz.SD_InputPanel_UI.instance;
if (panel == null) return "no panel";
panel.sampleSteps_slider?.SetSliderValue(2f, invokeCallback: true);
panel.CFG_scale_slider?.SetSliderValue(1f, invokeCallback: true);
panel.seed_intField?.SetValue("1");
panel.SetWidthHeight(256, 256);
var prompts = spz.StableDiffusion_Prompts_UI.instance;
prompts?.SetPositivePrompt("a red glossy cube on a table, studio lighting");
prompts?.SetNegativePrompt("");
spz.SD_Samplers.instance?.TrySelectSamplerByName("Euler", out _, out _);
int armed = spz.SD_ControlNetsList_UI.instance != null
    ? spz.SD_ControlNetsList_UI.instance.TryEnsureFlux1UnionDepthUnitArmed() : -1;
var hub = spz.StableDiffusion_Hub.instance;
if (hub == null) return "no hub";
bool deny = hub.DenyWithMessage_ifCantGenerate(allow_without_controlnets: false);
if (deny) return "denied armed=" + armed + " ckpt=" + (panel.models != null ? panel.models.selectedModel_name : "")
    + " cn=" + spz.Connection_MGR.is_sd_connected;
hub.Generate(false);
return "started armed=" + armed + " gen=" + hub._generating + " w=" + panel.width + " h=" + panel.height
    + " steps=" + (panel.sampleSteps_slider != null ? panel.sampleSteps_slider.value.ToString() : "?");
