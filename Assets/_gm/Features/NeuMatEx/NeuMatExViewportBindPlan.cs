// NeuMatEx_REV T12 / R23 / R210 — which source the viewport may show, and its caption.
// Pure logic only. No Unity calls, no on-mesh wiring, no HLSL. The caption always passes the forbidden-PT guard.

namespace spz.NeuMatEx {

public sealed class NeuMatExViewportBindPlan {
	public const string ModeWorkerPreview = "worker_preview";
	public const string ModeBaseColor = "base_color";
	public const string ModeNone = "none";
	public const string CaptionBaseColor = "base color";

	public string Mode = ModeNone;
	public string Caption = string.Empty;
	public bool ClaimsNeuralPathTrace;
}

public static class NeuMatExViewportBindPlanner {
	/// <summary>
	/// Prefer a worker-rendered preview (labelled "worker preview"). Fall back to base color only.
	/// Never claims neural path-trace (R23 / R201 / R210).
	/// </summary>
	public static NeuMatExViewportBindPlan Resolve(bool workerPreviewAvailable, bool baseColorAvailable) {
		if (workerPreviewAvailable) {
			return new NeuMatExViewportBindPlan {
				Mode = NeuMatExViewportBindPlan.ModeWorkerPreview,
				Caption = NeuMatExShaderBitMatchFixture.ViewportCaptionOrFail(NeuMatExShaderBitMatchFixture.ViewportLabel),
				ClaimsNeuralPathTrace = false
			};
		}
		if (baseColorAvailable) {
			return new NeuMatExViewportBindPlan {
				Mode = NeuMatExViewportBindPlan.ModeBaseColor,
				Caption = NeuMatExViewportBindPlan.CaptionBaseColor,
				ClaimsNeuralPathTrace = false
			};
		}
		return new NeuMatExViewportBindPlan {
			Mode = NeuMatExViewportBindPlan.ModeNone,
			Caption = string.Empty,
			ClaimsNeuralPathTrace = false
		};
	}
}

}
