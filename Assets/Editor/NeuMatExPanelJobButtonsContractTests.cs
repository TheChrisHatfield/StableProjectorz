using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-60: the panel gains Generate (path_c, table5) and TTO (mvp, table5, named arm) buttons. No train
// buttons and no A.4 layout. Requests name their layout explicitly. Nomad label theme stays on the gated helper and the
// panel-level RestoreBoundChromeUnder still unwinds it. Nothing here sets Success or InferComplete.
public sealed class NeuMatExPanelJobButtonsContractTests {

	static string Src(string relative) =>
		File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, relative));

	[Test]
	public void GenerateRequest_NamesPathCAndTable5() {
		JObject req = NeuMatExAddonManagerChrome.BuildJobStartRequest(NeuMatExJobApi.KindGenerate, "path_c");
		Assert.That((string)req["params"]["kind"], Is.EqualTo(NeuMatExJobApi.KindGenerate));
		Assert.That((string)req["params"]["profile"], Is.EqualTo("path_c"));
		Assert.That((string)req["params"]["decoder_layout"], Is.EqualTo(NeuMatExDecoderLayout.Table5TrmBasis));
		Assert.That(req["params"]["decoder_layout"].ToString(), Does.Not.Contain("a4"));
	}

	[Test]
	public void TtoRequest_NamesTable5AndItsArm() {
		JObject req = NeuMatExAddonManagerChrome.BuildJobStartRequest(NeuMatExJobApi.KindTto, "mvp");
		Assert.That((string)req["params"]["kind"], Is.EqualTo(NeuMatExJobApi.KindTto));
		Assert.That((string)req["params"]["decoder_layout"], Is.EqualTo(NeuMatExDecoderLayout.Table5TrmBasis));
		Assert.That((string)req["params"]["tto_arm"], Is.EqualTo(NeuMatExAddonManagerChrome.TtoArmButton));
		Assert.That(NeuMatExAddonManagerChrome.TtoArmButton, Is.EqualTo("uncertainty_guided"));
	}

	[Test]
	public void CompileRequest_UnchangedNoLayoutField() {
		JObject req = NeuMatExAddonManagerChrome.BuildJobStartRequest(NeuMatExJobApi.KindCompile, "mvp");
		Assert.That(req["params"]["decoder_layout"], Is.Null);
		Assert.That(req["params"]["tto_arm"], Is.Null);
	}

	[Test]
	public void Source_PanelHasNoTrainButtons_AndNoA4Mix() {
		string src = Src("_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs");
		Assert.That(src, Does.Contain("AddJobButton(row.transform, \"Generate\", NeuMatExJobApi.KindGenerate, \"path_c\", tmp);"));
		Assert.That(src, Does.Contain("AddJobButton(row.transform, \"TTO\", NeuMatExJobApi.KindTto, \"mvp\", tmp);"));
		Assert.That(src, Does.Not.Contain("\"Train\""));
		Assert.That(src, Does.Not.Contain("KindPathCThreeNetTrain, \"path_c\""));
		Assert.That(src, Does.Not.Contain("KindOwnBasisTrain, \"mvp\""));
		Assert.That(src, Does.Not.Contain("A4Extract"));
	}

	[Test]
	public void Source_NomadLabelsGated_AndPanelRestoreStillPresent() {
		string chrome = Src("_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs");
		int gated = 0;
		foreach (string line in chrome.Split('\n'))
			if (line.Contains("SpzUiThemeOps.ApplyBoundChromeTmp(")) gated++;
		Assert.That(gated, Is.GreaterThanOrEqualTo(2), "status label and each button label go through the gated helper");

		string addon = Src("_gm/Features/AddonSystem/AddonManager_UI.cs");
		Assert.That(addon, Does.Contain("SpzUiThemeOps.RestoreBoundChromeUnder(_panel.transform);"));
	}

	[Test]
	public void Source_JobButtonsGetGatedSelectableChrome() {
		string src = Src("_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs");
		int at = src.IndexOf("static void AddJobButton(", System.StringComparison.Ordinal);
		int end = src.IndexOf("\n\t}\r\n", at, System.StringComparison.Ordinal);
		Assert.That(at, Is.GreaterThan(0));
		string body = src.Substring(at, end - at);
		Assert.That(body, Does.Contain("SpzUiThemeOps.ApplyBoundChromeSelectable(btn, ButtonFace, ButtonAccent);"));
		Assert.That(src, Does.Contain("public static readonly Color ButtonFace"));
	}

	[Test]
	public void Source_NoSuccessOrInferenceSet() {
		string src = Src("_gm/Features/NeuMatEx/NeuMatExAddonManagerChrome.cs");
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
	}
}
