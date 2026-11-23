using System;

namespace spz {

	/// <summary>
	/// Hunyuan 2.0 / Trellis 1 internals keep running after pip/install.py failure.
	/// Hub may show install-failed-continued; <b>ready</b> only when 3D <c>/ping</c> is up.
	/// Spec R4.1. docs/specs/download-manager-2.
	/// </summary>
	public static class DownloadManager2InstallSignals {

		public const string PhaseLaunching = "launching";
		public const string PhaseInstalling = "installing";
		public const string PhaseInstallFailedContinued = "install failed (bat continued)";
		public const string PhaseWaitingPing = "waiting for 3D server";
		public const string PhaseReady = "ready";
		public const string PhaseFailed = "failed";
		public const string PhaseCancelled = "cancelled";

		public static bool LooksLikePipOrInstallPyFailure(string line){
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line;
			bool pip = s.IndexOf("pip", StringComparison.OrdinalIgnoreCase) >= 0;
			bool instPy = s.IndexOf("install.py", StringComparison.OrdinalIgnoreCase) >= 0;
			if(!pip && !instPy){ return false; }
			if(s.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Traceback", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Could not", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("exit code", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		/// <summary>Ready is exclusively ping. Pip failure never promotes to ready.</summary>
		public static string NextSpzPhase(
			bool pingOk,
			bool sawInstallFailContinued,
			bool cancelled,
			float elapsedUnscaledSeconds,
			bool firstRun,
			bool stallNoStdoutHidden
		){
			if(cancelled){ return PhaseCancelled; }
			if(pingOk){ return PhaseReady; }
			float ceiling = firstRun ? 10800f : 3600f;
			if(elapsedUnscaledSeconds >= ceiling){ return PhaseFailed; }
			if(stallNoStdoutHidden && elapsedUnscaledSeconds >= 600f){ return PhaseFailed; }
			if(sawInstallFailContinued){ return PhaseInstallFailedContinued; }
			if(elapsedUnscaledSeconds > 30f){ return PhaseWaitingPing; }
			return PhaseInstalling;
		}
	}
}
