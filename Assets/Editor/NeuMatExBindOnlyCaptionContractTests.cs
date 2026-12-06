using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-59: an RPC accept with host_ok false is a bind-only outcome, not a started job. The panel caption
// must not say "started" for it. Nothing here sets Success or InferComplete.
public sealed class NeuMatExBindOnlyCaptionContractTests {

	[Test]
	public void AcceptedButBindOnly_CaptionIsBindOnly_NotStarted() {
		var r = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject { ["success"] = true, ["host_ok"] = false, ["error"] = "" }
		};
		string cap = NeuMatExAddonManagerChrome.CaptionForResponse(r);
		Assert.That(cap, Is.EqualTo("bind-only"));
		Assert.That(cap, Does.Not.Contain("started"));
	}

	[Test]
	public void AcceptedButHostRefused_CaptionCarriesHostError() {
		var r = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject {
				["success"] = true,
				["host_ok"] = false,
				["host_error"] = "t10 loader not wired: no sidecar beside the .spz (fail closed)"
			}
		};
		string cap = NeuMatExAddonManagerChrome.CaptionForResponse(r);
		Assert.That(cap, Does.StartWith("bind-only: t10 loader not wired"));
		Assert.That(cap.Length, Is.LessThanOrEqualTo("bind-only: ".Length + 60));
		Assert.That(cap, Does.Not.Contain("started"));
	}

	[Test]
	public void AcceptedWithHostOk_NoInference_IsNotStarted() {
		var r = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject { ["success"] = true, ["host_ok"] = true, ["error"] = "" }
		};
		// cmp-72: host accept without an explicit inference_complete true is never "started" (R48).
		Assert.That(NeuMatExAddonManagerChrome.CaptionForResponse(r), Is.EqualTo("accepted: no inference"));
	}

	[Test]
	public void AcceptedWithInferenceComplete_IsStarted() {
		var r = new JObject {
			["jsonrpc"] = "2.0",
			["result"] = new JObject { ["success"] = true, ["host_ok"] = true, ["inference_complete"] = true, ["error"] = "" }
		};
		Assert.That(NeuMatExAddonManagerChrome.CaptionForResponse(r), Is.EqualTo("started"));
	}

	[Test]
	public void Source_CaptionGatesStartedOnHostOk() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs"));
		Assert.That(src, Does.Contain("bool hostOk ="));
		Assert.That(src, Does.Contain("\"bind-only\""));
	}
}
