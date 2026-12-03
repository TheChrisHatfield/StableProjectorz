using System;

namespace spz {

	/// <summary>
	/// Pack-agnostic installer honesty. Vendor internals may keep running after pip/install.py
	/// failure. 3D <b>ready</b> only when <c>/ping</c> is up. Spec R4.1. docs/specs/download-manager-2.
	/// </summary>
	public static class DownloadManager2InstallSignals {

		public const string PhaseLaunching = "launching";
		public const string PhaseInstalling = "installing";
		/// <summary>Silence after which the live label is replaced by a "no new output" status (matches the launch stall check).</summary>
		public const float SilentWarnSeconds = 600f;
		public const string PhaseInstallFailedContinued = "install failed (bat continued)";
		public const string PhaseWaitingPing = "waiting for 3D server";
		public const string PhaseReady = "ready";
		public const string PhaseFailed = "failed";
		public const string PhaseCancelled = "cancelled";
		public const string PhaseUninstalling = "uninstalling";
		public const string PhaseUninstalled = "uninstalled";
		public const string PhaseUninstallBlockedByServer = "failed: stop the 3D server before uninstalling";
		public const string PhaseWaitingBrowser = "waiting for browser";
		public const string PhaseBrowserReady = "browser ready";

		public static bool LooksLikePipOrInstallPyFailure(string line){
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line;
			bool pip = s.IndexOf("pip", StringComparison.OrdinalIgnoreCase) >= 0;
			bool instPy = s.IndexOf("install.py", StringComparison.OrdinalIgnoreCase) >= 0;
			if(!pip && !instPy){ return false; }
			if(s.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Traceback", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("exit code", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		/// <summary>
		/// Evidence that an earlier pip/install.py failure line was recovered from (pip finished a
		/// package, or the server came up). Clears the sticky failure flag so the dock follows the
		/// newest log state instead of an old, already-recovered error.
		/// </summary>
		public static bool LooksLikeInstallRecovered(string line){
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			if(line.IndexOf("Successfully installed", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return LooksLikeServerRunning(line);
		}

		/// <summary>
		/// Newest-line-wins update for the sticky pip-failure flag. A failure line sets it, a recovery
		/// line clears it, any other line leaves it unchanged.
		/// </summary>
		public static bool NextSawInstallFailContinued(bool current, string line){
			if(LooksLikePipOrInstallPyFailure(line)){ return true; }
			if(LooksLikeInstallRecovered(line)){ return false; }
			return current;
		}

		/// <summary>
		/// One short line for the dock. Never dump pip / paths / traceback.
		/// Spec R4.1 installer honesty without vendor-console UX. docs/specs/download-manager-2.
		/// </summary>
		public static string UserFacingStatus(DownloadManager2Job job){
			if(job == null){ return "Waiting."; }
			if(job.listenPortBusyAtLaunch && job.launchIsGradio
			   && (string.Equals(job.phase, PhaseLaunching, StringComparison.OrdinalIgnoreCase)
			       || string.Equals(job.phase, PhaseInstalling, StringComparison.OrdinalIgnoreCase)
			       || string.Equals(job.phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)
			       || string.Equals(job.phase, PhaseBrowserReady, StringComparison.OrdinalIgnoreCase))){
				return "That port is already in use. Stop the other app if this is the wrong window.";
			}
			bool live = DownloadManager2.JobHasOwnedProcess(job) || job.launchDetached;
			// waiting-for-ping is a 30s timer, not "downloads finished". The 3D-server copy and pulse
			// bar are only for the real boot (uvicorn / "Server starting…"), not file 1 of N at 100%.
			if(IsWaitingForListen(job.phase)){
				bool final = LooksLikeFinalServerStart(job);
				if(live && job.silentForSeconds >= SilentWarnSeconds){
					int mins = (int)(job.silentForSeconds / 60f);
					if(!final){
						return "No new output for " + mins + " min. The installer may be waiting on a slow download. It is still running.";
					}
					return string.Equals(job.phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)
						? "Still starting the browser app. No new output for " + mins + " min. It is not stuck — wait until it opens."
						: "Still starting the 3D server. No new output for " + mins + " min. It is not stuck — wait until this card says Ready.";
				}
				if(!final){
					if(live && !string.IsNullOrEmpty(job.liveActivity)){
						return job.sawInstallFailContinued
							? job.liveActivity + " (an earlier step had an error; the script kept going)"
							: job.liveActivity;
					}
					return FriendlyPhase(PhaseInstalling);
				}
				return UserFacingStatus(job.phase, job.log, job.sawInstallFailContinued, live);
			}
			// Live command-window activity wins while the bat runs (hidden or visible). An earlier
			// step error stays visible as a suffix, not as the headline.
			// The live label is only the last line the installer printed. When it goes quiet (e.g. pip stuck on a
			// download), keep saying so instead of freezing on an old "Downloading… NN%".
			if(live && IsLiveActivityPhase(job.phase) && job.silentForSeconds >= SilentWarnSeconds){
				int mins = (int)(job.silentForSeconds / 60f);
				return "No new output for " + mins + " min. The installer may be waiting on a slow download. It is still running.";
			}
			if(live && IsLiveActivityPhase(job.phase) && !string.IsNullOrEmpty(job.liveActivity)){
				return job.sawInstallFailContinued
					? job.liveActivity + " (an earlier step had an error; the script kept going)"
					: job.liveActivity;
			}
			return UserFacingStatus(job.phase, job.log, job.sawInstallFailContinued, live);
		}

		public static string UserFacingStatus(string phase, System.Collections.Generic.IList<string> log, bool sawInstallFailContinued){
			return UserFacingStatus(phase, log, sawInstallFailContinued, false);
		}

		public static string UserFacingStatus(
			string phase,
			System.Collections.Generic.IList<string> log,
			bool sawInstallFailContinued,
			bool generatorStillRunning
		){
			if(string.Equals(phase, PhaseCancelled, StringComparison.OrdinalIgnoreCase)){
				return "Stopped.";
			}
			if(string.Equals(phase, PhaseUninstalling, StringComparison.OrdinalIgnoreCase)
			   || string.Equals(phase, PhaseUninstalled, StringComparison.OrdinalIgnoreCase)){
				return FriendlyPhase(phase);
			}
			if(string.Equals(phase, PhaseReady, StringComparison.OrdinalIgnoreCase)){
				return "Ready.";
			}
			if(string.Equals(phase, PhaseBrowserReady, StringComparison.OrdinalIgnoreCase)){
				return FriendlyPhase(phase);
			}
			if(phase == "downloading" || phase == "extracting"){
				return FriendlyPhase(phase);
			}
			if(string.Equals(phase, PhaseLaunching, StringComparison.OrdinalIgnoreCase)
			   || string.Equals(phase, PhaseInstalling, StringComparison.OrdinalIgnoreCase)
			   || phase == "idle"){
				return FriendlyPhase(phase);
			}
			string hint = HintFromNewestLog(log);
			bool failed = string.Equals(phase, PhaseFailed, StringComparison.OrdinalIgnoreCase)
				|| (!string.IsNullOrEmpty(phase) && phase.StartsWith("failed", StringComparison.OrdinalIgnoreCase));
			if(failed){
				bool pipNet = hint != null
					&& (hint.IndexOf("internet", StringComparison.OrdinalIgnoreCase) >= 0
					    || hint.IndexOf("package", StringComparison.OrdinalIgnoreCase) >= 0);
				if(pipNet){
					if(generatorStillRunning){
						return sawInstallFailContinued
							? "Setup had a problem, but the script kept going. Waiting for the 3D server…"
							: FriendlyPhase(PhaseWaitingPing);
					}
					return "Something went wrong. You can inspect the folder or try again.";
				}
				if(hint != null){ return hint; }
				if(generatorStillRunning){
					return sawInstallFailContinued
						? "Setup had a problem, but the script kept going. Waiting for the 3D server…"
						: FriendlyPhase(PhaseWaitingPing);
				}
				if(phase != null && phase.IndexOf("7960", StringComparison.Ordinal) >= 0){
					return "Port 7960 is already in use.";
				}
				if(phase != null && phase.IndexOf("already in use", StringComparison.OrdinalIgnoreCase) >= 0){
					return "That port is already in use.";
				}
				if(phase != null && phase.IndexOf("ampersand", StringComparison.OrdinalIgnoreCase) >= 0){
					return "This folder name has &, which breaks the installer. Rename the folder without & and try again.";
				}
				if(phase != null && phase.IndexOf("before uninstalling", StringComparison.OrdinalIgnoreCase) >= 0){
					return "Stop the 3D server window first, then uninstall.";
				}
				if(phase != null && phase.IndexOf("outside pack", StringComparison.OrdinalIgnoreCase) >= 0){
					return "That script is not in this pack folder.";
				}
				if(phase != null && phase.IndexOf("uninstall folder", StringComparison.OrdinalIgnoreCase) >= 0){
					return "Couldn't remove the folder. Close anything using those files, then try Uninstall again.";
				}
				return "Something went wrong. You can inspect the folder or try again.";
			}
			bool waiting = string.Equals(phase, PhaseWaitingPing, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(phase, PhaseInstallFailedContinued, StringComparison.OrdinalIgnoreCase);
			if(waiting){
				if(sawInstallFailContinued || string.Equals(phase, PhaseInstallFailedContinued, StringComparison.OrdinalIgnoreCase)){
					return string.Equals(phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)
						? "Setup had a problem, but the script kept going. Waiting for the browser app…"
						: "Setup had a problem, but the script kept going. Waiting for the 3D server…";
				}
				return FriendlyPhase(phase);
			}
			if(hint != null){ return hint; }
			if(sawInstallFailContinued){
				return "Setup had a problem, but the script kept going. Waiting for the 3D server…";
			}
			return FriendlyPhase(phase);
		}

		/// <summary>Newest classified line wins so a recovered pip run is not stuck on an old DNS error.</summary>
		static string HintFromNewestLog(System.Collections.Generic.IList<string> log){
			if(log == null || log.Count == 0){ return null; }
			int start = log.Count > 16 ? log.Count - 16 : 0;
			for(int i = log.Count - 1; i >= start; i--){
				string s = log[i];
				if(string.IsNullOrEmpty(s)){ continue; }
				if(LooksLikeServerStarting(s)){ return null; }
				if(LooksLikePipIndexRetry(s)){ continue; }
				if(LooksLikeNetworkFailure(s)){
					return "Can't reach the internet. Check your connection and try again.";
				}
				if(LooksLikeMissingPackage(s)){
					return "Couldn't download a required package.";
				}
				if(LooksLikePipBootstrap(s)){ return "Installing extra pieces…"; }
				if(LooksLikePythonSetup(s)){ return "Setting up Python…"; }
			}
			return null;
		}

		/// <summary>
		/// Strict "server is actually running" markers for the launcher-exit gate. Deliberately excludes
		/// generic words (e.g. "Gradio") that appear in pip package lines during install.
		/// </summary>
		public static bool LooksLikeServerRunning(string s){
			if(string.IsNullOrEmpty(s)){ return false; }
			if(s.IndexOf("Uvicorn running", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Application startup complete", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return BindUrlAfterListenPhrase(s);
		}

		public static bool LooksLikeServerStarting(string s){
			if(string.IsNullOrEmpty(s)){ return false; }
			if(s.IndexOf("Uvicorn", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Application startup", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("main_api", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(BindUrlAfterListenPhrase(s)){ return true; }
			if(s.IndexOf(":7960", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf(":8080", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf(":7860", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("API Server is starting", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Starting the StableProjectorz API", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("[INIT]", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		/// <summary>
		/// Gradio/Uvicorn bind is the token right after "Running on" / "Listening on".
		/// "Running on CUDA" and "Running on Windows, see https://…" must not count.
		/// </summary>
		static bool BindUrlAfterListenPhrase(string s){
			if(string.IsNullOrEmpty(s)){ return false; }
			return PhraseFollowedByBind(s, "Running on") || PhraseFollowedByBind(s, "Listening on");
		}

		static bool PhraseFollowedByBind(string s, string phrase){
			int i = s.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
			if(i < 0){ return false; }
			string rest = s.Substring(i + phrase.Length).TrimStart();
			if(rest.StartsWith("local URL", StringComparison.OrdinalIgnoreCase)){
				int colon = rest.IndexOf(':');
				if(colon < 0){ return false; }
				rest = rest.Substring(colon + 1).TrimStart();
			}
			if(rest.StartsWith("http://", StringComparison.OrdinalIgnoreCase)){ return true; }
			if(rest.StartsWith("https://", StringComparison.OrdinalIgnoreCase)){ return true; }
			if(rest.StartsWith("127.0.0.1:", StringComparison.OrdinalIgnoreCase)){ return true; }
			if(rest.StartsWith("0.0.0.0:", StringComparison.OrdinalIgnoreCase)){ return true; }
			return false;
		}

		static bool LooksLikeNetworkFailure(string s){
			if(s.IndexOf("getaddrinfo", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("NewConnectionError", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Failed to establish a new connection", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("NameResolutionError", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		/// <summary>
		/// Vendor pip lists <c>pypi.ngc.nvidia.com</c>; capture 20261127 retried it ~4 min per lock line
		/// (<c>getaddrinfo failed</c>) then continued on PyPI. Not an install failure and not "no internet".
		/// </summary>
		public static bool LooksLikePipIndexRetry(string s){
			if(string.IsNullOrEmpty(s)){ return false; }
			if(s.IndexOf("pypi.ngc.nvidia.com", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return s.IndexOf("WARNING: Retrying", StringComparison.OrdinalIgnoreCase) >= 0 && LooksLikeNetworkFailure(s);
		}

		static bool LooksLikeMissingPackage(string s){
			if(s.IndexOf("Could not find a version that satisfies", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("No matching distribution", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		static bool LooksLikePipBootstrap(string s){
			// Do not treat "Looking in indexes:" as bootstrap — pip prints it before every
			// Collecting stretch (capture: after torch, before lock line 9, before custom wheels).
			if(s.IndexOf("Bootstrapping pip", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("get-pip", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Downloading", StringComparison.OrdinalIgnoreCase) >= 0 && s.IndexOf("pip", StringComparison.OrdinalIgnoreCase) >= 0
			   && s.IndexOf("get-pip", StringComparison.OrdinalIgnoreCase) < 0
			   && s.IndexOf("huggingface", StringComparison.OrdinalIgnoreCase) < 0){ return true; }
			return false;
		}

		static bool LooksLikePythonSetup(string s){
			if(s.IndexOf("Setting up environment", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Portable Python", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("sitecustomize", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			if(s.IndexOf("Cleaning packages", StringComparison.OrdinalIgnoreCase) >= 0){ return true; }
			return false;
		}

		/// <summary>
		/// Parses one backend progress line that carries byte counts ("file: x/y MB (nn%)").
		/// file = text before the first ':' (or "file" if none). Returns false when the line has no byte counts.
		/// "x/y MB", "x/y GB", "x/y KiB", tqdm-style "1.2G/2.3G". Units are required on the total so bare
		/// counts like "2/10 files" are not read as bytes. The done unit is optional and defaults to the total's.
		/// </summary>
		static readonly System.Text.RegularExpressions.Regex ByteCountRegex = new System.Text.RegularExpressions.Regex(
			@"(\d+(?:\.\d+)?)\s*([KMGT]?i?B?)?\s*/\s*(\d+(?:\.\d+)?)\s*([KMGT]i?B?|B)\b",
			System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.IgnoreCase);

		/// <summary>Bytes per unit prefix (binary). Bare "B" or no unit is 1.</summary>
		static double UnitMultiplier(string unit){
			if(string.IsNullOrEmpty(unit)){ return 1d; }
			switch(char.ToUpperInvariant(unit[0])){
				case 'K': return 1024d;
				case 'M': return 1048576d;
				case 'G': return 1073741824d;
				case 'T': return 1099511627776d;
				default: return 1d;
			}
		}

		public static bool TryParseFileBytes(string line, out string file, out double doneMB, out double totalMB){
			file = null; doneMB = 0; totalMB = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line.Trim();
			var m = ByteCountRegex.Match(s);
			if(!m.Success){ return false; }
			var inv = System.Globalization.CultureInfo.InvariantCulture;
			var style = System.Globalization.NumberStyles.Float;
			if(!double.TryParse(m.Groups[1].Value, style, inv, out double doneRaw)){ return false; }
			if(!double.TryParse(m.Groups[3].Value, style, inv, out double totalRaw)){ return false; }
			string totalUnit = m.Groups[4].Value;
			string doneUnit = string.IsNullOrEmpty(m.Groups[2].Value) ? totalUnit : m.Groups[2].Value;
			const double MB = 1048576d;
			doneMB = doneRaw * UnitMultiplier(doneUnit) / MB;
			totalMB = totalRaw * UnitMultiplier(totalUnit) / MB;
			if(totalMB <= 0){ return false; }
			// Name is only the `foo:` prefix *before* the byte match. A later `0:00:33` eta on pip
			// lines must not become the file key (capture: "3.5/3.5 GB 100.9 MB/s  0:00:33").
			int colon = s.IndexOf(':');
			string name = (colon > 0 && colon < m.Index) ? s.Substring(0, colon).Trim() : "";
			file = (name.Length > 0 && name.Length < 200) ? name : "file";
			return true;
		}

		/// <summary>
		/// Banner printed just before a byte meter, e.g. capture "Downloading dinov3 from mirror 1/2: url"
		/// or pip "Downloading torch-….whl (3461.4 MB)". Used as the file key so two meters do not overwrite.
		/// </summary>
		public static bool TryParseDownloadBanner(string line, out string name){
			name = null;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line.Trim();
			var fromMirror = System.Text.RegularExpressions.Regex.Match(
				s, @"^Downloading\s+(.+?)\s+from\s+mirror\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(fromMirror.Success){
				name = fromMirror.Groups[1].Value.Trim();
				return name.Length > 0 && name.Length < 200;
			}
			if(s.IndexOf(".whl.metadata", StringComparison.OrdinalIgnoreCase) >= 0){ return false; }
			if(!s.StartsWith("Downloading", StringComparison.OrdinalIgnoreCase)){ return false; }
			var artifact = System.Text.RegularExpressions.Regex.Match(
				s, @"([A-Za-z0-9._+\-%]+\.(?:whl|zip|safetensors|gguf|bin|pt|ckpt|pth|onnx|tar\.gz|tgz))\b",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!artifact.Success){ return false; }
			name = artifact.Groups[1].Value.Trim();
			return name.Length > 0 && name.Length < 200;
		}

		/// <summary>
		/// Stable key for <see cref="DownloadManager2Job.fileBytes"/>. Bare meters ("0.5/1074.1 MB") have no colon,
		/// so the parser returns "file"; without a distinct key every download overwrites the last and the bar
		/// jumps to 100% of the current file only (see logs/install-capture).
		/// </summary>
		public static string ResolveFileKey(string parsedName, string pendingLabel, double totalMB){
			if(!string.IsNullOrEmpty(parsedName) && !string.Equals(parsedName, "file", StringComparison.Ordinal)){
				return parsedName;
			}
			if(!string.IsNullOrEmpty(pendingLabel)){ return pendingLabel; }
			return "bytes:" + totalMB.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
		}

		/// <summary>Whole percent from a meter line, or -1 when the line is not a download meter.</summary>
		public static int PercentFromMeterLine(string line){
			if(string.IsNullOrWhiteSpace(line)){ return -1; }
			var named = System.Text.RegularExpressions.Regex.Match(
				line, @"(\d+(?:\.\d+)?)/(\d+(?:\.\d+)?)\s*MB\s*\((\d+)%\)");
			if(named.Success && int.TryParse(named.Groups[3].Value, out int listed)){
				return Math.Max(0, Math.Min(100, listed));
			}
			if(TryParseFileBytes(line, out _, out double doneMB, out double totalMB) && totalMB > 0){
				var anyPct = System.Text.RegularExpressions.Regex.Match(line, @"(\d+)%");
				if(anyPct.Success && int.TryParse(anyPct.Groups[1].Value, out int raw)){
					return Math.Max(0, Math.Min(100, raw));
				}
				int fromBytes = (int)Math.Floor(100.0 * doneMB / totalMB);
				return Math.Max(0, Math.Min(100, fromBytes));
			}
			if(TryParseProgressPercent(line, out int loose)){ return loose; }
			return -1;
		}

		/// <summary>True when this stdout chunk is a live \r meter (bytes or percent-only).</summary>
		public static bool LineLooksLikeProgressMeter(string line){
			if(TryParseFileBytes(line, out _, out _, out _)){ return true; }
			return TryParseProgressPercent(line, out _);
		}

		/// <summary>
		/// Percent-only meters used by Hunyuan HF tqdm, Trellis 1 git, and git-lfs — no x/y MB on the line.
		/// Rejects bare "11%" in version strings.
		/// </summary>
		public static bool TryParseProgressPercent(string line, out int pct){
			pct = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line.Trim();
			var git = System.Text.RegularExpressions.Regex.Match(s,
				@"(?:Receiving objects|Resolving deltas|Filtering content|Downloading LFS objects)\s*:\s*(\d{1,3})%",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(git.Success && int.TryParse(git.Groups[1].Value, out pct)){
				return pct >= 0 && pct <= 100;
			}
			var bar = System.Text.RegularExpressions.Regex.Match(s, @"(\d{1,3})%\s*\|");
			if(bar.Success && int.TryParse(bar.Groups[1].Value, out pct)){
				return pct >= 0 && pct <= 100;
			}
			var downloading = System.Text.RegularExpressions.Regex.Match(s,
				@"^Downloading:\s+(\d{1,3})%", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(downloading.Success && int.TryParse(downloading.Groups[1].Value, out pct)){
				return pct >= 0 && pct <= 100;
			}
			return false;
		}

		/// <summary>
		/// Total file count the backend announces: "2/10 files", "of 7 files", "file 2 of 7", "Fetching 10 files".
		/// Returns false unless the count is greater than one.
		/// </summary>
		public static bool TryParseAnnouncedFileCount(string line, out int count){
			count = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line.Trim();
			var m = System.Text.RegularExpressions.Regex.Match(s, @"(?:/|\bof\s*)\s*(\d+)\s*(?:files?|items?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ m = System.Text.RegularExpressions.Regex.Match(s, @"\bfile\s*\d+\s*of\s*(\d+)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
			if(!m.Success){ m = System.Text.RegularExpressions.Regex.Match(s, @"\b(\d+)\s+(?:files|items)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
			if(!m.Success){ return false; }
			return int.TryParse(m.Groups[1].Value, out count) && count > 1;
		}

		/// <summary>
		/// The backend's own size note, e.g. "(~14GB total)", "about 6 GB", "14 GB total". Returns MB.
		/// </summary>
		public static bool TryParseExpectedTotalMB(string line, out double mb){
			mb = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"~\s*(\d+(?:\.\d+)?)\s*(GB|MB)\s*total", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){
				m = System.Text.RegularExpressions.Regex.Match(line,
					@"(?:about|approx(?:imately)?)\s+(\d+(?:\.\d+)?)\s*(GB|MB)\b",
					System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			}
			if(!m.Success){
				m = System.Text.RegularExpressions.Regex.Match(line,
					@"(\d+(?:\.\d+)?)\s*(GB|MB)\s*total", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			}
			if(!m.Success){ return false; }
			double v = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
			mb = m.Groups[2].Value.Equals("GB", StringComparison.OrdinalIgnoreCase) ? v * 1024d : v;
			return mb > 0;
		}

		/// <summary>
		/// pip/HF size in parentheses on the banner, e.g. "Downloading torch-….whl (3461.4 MB)".
		/// Approximate file total before any meter ticks. Not an overall pack total.
		/// </summary>
		public static bool TryParseStatedFileSizeMB(string line, out double mb){
			mb = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			if(line.IndexOf(".whl.metadata", StringComparison.OrdinalIgnoreCase) >= 0){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"\((\d+(?:\.\d+)?)\s*(GB|MB)\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ return false; }
			double v = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
			mb = m.Groups[2].Value.Equals("GB", StringComparison.OrdinalIgnoreCase) ? v * 1024d : v;
			return mb > 0;
		}

		/// <summary>Capture: <c>Collecting absl-py==… (from -r …requirements-lock.txt (line 9))</c>.</summary>
		public static bool TryParseRequirementsLockLine(string line, out int lockLine){
			lockLine = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"requirements-lock\.txt\s*\(line\s+(\d+)\)",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ return false; }
			return int.TryParse(m.Groups[1].Value, out lockLine) && lockLine > 0;
		}

		/// <summary>Capture: <c>Installing collected packages: torchaudio, torchvision, torch</c> — unpack starts; HTTP meters may already be 100%.</summary>
		/// <summary>
		/// install.py HF step: <c>  sparse_structure_decoder  (microsoft/TRELLIS-image-large/ckpts/…)</c>
		/// No byte meter; disk free in the capture dropped while these names printed.
		/// </summary>
		public static bool TryParseHfWeightName(string line, out string name){
			name = null;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			string s = line.Trim();
			if(s.StartsWith("Downloading", StringComparison.OrdinalIgnoreCase)){ return false; }
			if(s.StartsWith("Collecting", StringComparison.OrdinalIgnoreCase)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(s,
				@"^([A-Za-z][A-Za-z0-9_]{2,80})\s+\(([^)]+/[^)]+)\)$");
			if(!m.Success){ return false; }
			string inside = m.Groups[2].Value;
			if(inside.IndexOf("ckpt", StringComparison.OrdinalIgnoreCase) < 0
			   && inside.IndexOf("microsoft/", StringComparison.OrdinalIgnoreCase) < 0
			   && inside.IndexOf("huggingface", StringComparison.OrdinalIgnoreCase) < 0
			   && inside.IndexOf("TRELLIS", StringComparison.OrdinalIgnoreCase) < 0){
				return false;
			}
			name = m.Groups[1].Value;
			return true;
		}

		public static bool TryParseInstallingCollected(string line, out string names){
			names = null;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			const string prefix = "Installing collected packages:";
			int i = line.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
			if(i < 0){ return false; }
			names = line.Substring(i + prefix.Length).Trim();
			return names.Length > 0;
		}

		public const float PipBannerBurstWindowSeconds = 0.5f;
		public const int PipBannerBurstListingCount = 3;
		/// <summary>Wheels smaller than this in a burst are a post-resolve listing, not new downloads. Capture xformers was 100.2 MB; torch was 3461 MB.</summary>
		public const double PipListingMaxMB = 128.0;
		/// <summary>Synthetic fileBytes key for the HF/models step (no per-weight meters in the capture).</summary>
		public const string ModelsFileKey = "models";
		/// <summary>Observed NGC index retry cadence in capture 20261127 (~4:08 per lock line).</summary>
		public const float PipLockSecondsPerLine = 248f;

		public static void ClearPipIndexState(DownloadManager2Job job){
			if(job == null){ return; }
			job.modelsStepPrior = false;
			job.pipLockLine = 0;
			job.pipLockTotal = 0;
			job.pipLockLineAtFirst = 0;
			job.pipLockFirstUnscaled = -1f;
			job.pipBannerBurst = 0;
			job.lastPipBannerUnscaled = -1f;
			job.pipUnpacking = false;
			job.pipMeterEtaSeconds = -1f;
			job.pipMeterMBps = 0;
			job.packDriveFreeBytesAtSample = -1;
			job.nextPackDriveSampleUnscaled = 0f;
		}

		public static void NotePipLockLine(DownloadManager2Job job, int lockLine, float nowUnscaled){
			if(job == null || lockLine <= 0){ return; }
			if(job.pipLockLineAtFirst <= 0){
				job.pipLockLineAtFirst = lockLine;
				job.pipLockFirstUnscaled = nowUnscaled;
			}
			if(lockLine > job.pipLockLine){ job.pipLockLine = lockLine; }
			if(job.pipLockTotal < job.pipLockLine){ job.pipLockTotal = job.pipLockLine; }
		}

		public static int CountRequirementsLockEntries(string packAbs){
			if(string.IsNullOrEmpty(packAbs)){ return 0; }
			string[] candidates = {
				System.IO.Path.Combine(packAbs, "code", "requirements-lock.txt"),
				System.IO.Path.Combine(packAbs, "requirements-lock.txt")
			};
			for(int c = 0; c < candidates.Length; c++){
				if(!System.IO.File.Exists(candidates[c])){ continue; }
				int n = 0;
				try {
					foreach(string raw in System.IO.File.ReadAllLines(candidates[c])){
						string t = raw == null ? "" : raw.Trim();
						if(t.Length == 0 || t[0] == '#'){ continue; }
						n++;
					}
				} catch { return 0; }
				return n;
			}
			return 0;
		}

		public static void NotePipUnpacking(DownloadManager2Job job){
			if(job == null){ return; }
			job.pipUnpacking = true;
			job.pipMeterEtaSeconds = -1f;
		}

		/// <summary>
		/// Capture: <c>Successfully installed torch-2.8.0+cu128 torchaudio-…</c> is when unpack finished
		/// (~3.5 min after collected, while free disk dropped). Mark those wheel rows complete.
		/// </summary>
		public static bool TryParseSuccessfullyInstalled(string line, out string names){
			names = null;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			const string prefix = "Successfully installed";
			int i = line.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
			if(i < 0){ return false; }
			names = line.Substring(i + prefix.Length).Trim();
			return names.Length > 0;
		}

		public static void CompleteInstalledPackages(DownloadManager2Job job, string line){
			if(job == null || job.fileBytes.Count == 0){ return; }
			string names = null;
			if(TryParseSuccessfullyInstalled(line, out names)){ /* space-separated dist names */ }
			else if(TryParseInstallingCollected(line, out names)){ /* kept for tests that pass collected */ }
			else { return; }
			string[] parts = names.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
			for(int i = 0; i < parts.Length; i++){
				string raw = (parts[i] ?? "").Trim();
				if(raw.Length < 2){ continue; }
				var m = System.Text.RegularExpressions.Regex.Match(raw, @"^([A-Za-z_][A-Za-z0-9_.]*)");
				parts[i] = m.Success ? m.Groups[1].Value : raw;
			}
			System.Array.Sort(parts, (a, b) => (b ?? "").Length.CompareTo((a ?? "").Length));
			for(int i = 0; i < parts.Length; i++){
				string name = parts[i];
				if(string.IsNullOrEmpty(name) || name.Length < 2){ continue; }
				foreach(var kv in job.fileBytes){
					if(kv.Value == null || kv.Value.Length < 2){ continue; }
					if(kv.Key != null && kv.Key.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0){
						kv.Value[0] = kv.Value[1];
					}
				}
			}
			job.pipUnpacking = false;
			job.pipMeterEtaSeconds = -1f;
			job.pipMeterMBps = 0;
			job.lastProgress = job.FileBytesFraction();
		}

		/// <summary>Capture script <c>speedPattern</c>: <c>102.7 MB/s</c> on pip meters.</summary>
		public static bool TryParseMeterSpeedMBps(string line, out double mbps){
			mbps = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"(\d+(?:\.\d+)?)\s*([KMGT]i?B)\s*/\s*s(?:ec)?\b",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ return false; }
			if(!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float,
				System.Globalization.CultureInfo.InvariantCulture, out double v)){ return false; }
			double mul = UnitMultiplier(m.Groups[2].Value) / 1048576d;
			mbps = v * mul;
			return mbps > 0 && !double.IsNaN(mbps) && !double.IsInfinity(mbps);
		}

		/// <summary>
		/// Only the pip <c>eta H:MM:SS</c> word. A trailing <c>0:00:34</c> at 100% is elapsed (capture torch line).
		/// </summary>
		public static bool TryParseMeterEtaSeconds(string line, out float seconds){
			seconds = -1f;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"\beta\s+(\d+):(\d{2}):(\d{2})\b",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ return false; }
			if(!int.TryParse(m.Groups[1].Value, out int h)){ return false; }
			if(!int.TryParse(m.Groups[2].Value, out int min)){ return false; }
			if(!int.TryParse(m.Groups[3].Value, out int s)){ return false; }
			seconds = h * 3600f + min * 60f + s;
			return true;
		}

		public static bool TryPipMeterSecondsLeft(DownloadManager2Job job, out double seconds){
			seconds = 0;
			if(job == null || job.pipUnpacking){ return false; }
			if(job.pipMeterEtaSeconds >= 1f){
				seconds = job.pipMeterEtaSeconds;
				return true;
			}
			if(job.pipMeterMBps <= 0.05){ return false; }
			double remain = 0;
			foreach(var kv in job.fileBytes){
				if(kv.Value == null || kv.Value.Length < 2){ continue; }
				remain += Math.Max(0d, kv.Value[1] - kv.Value[0]);
			}
			if(remain < 0.5){ return false; }
			seconds = remain / job.pipMeterMBps;
			return seconds > 0 && !double.IsNaN(seconds) && !double.IsInfinity(seconds);
		}

		/// <summary>
		/// pip printed every wheel size in ~1 s after the lockfile resolve (capture 10:05).
		/// True = treat as already on disk (done = total). False = real download (torch-sized banner).
		/// </summary>
		public static bool NotePipWheelBanner(DownloadManager2Job job, float nowUnscaled){
			if(job == null){ return false; }
			if(job.lastPipBannerUnscaled >= 0f
			   && (nowUnscaled - job.lastPipBannerUnscaled) <= PipBannerBurstWindowSeconds){
				job.pipBannerBurst++;
			} else {
				job.pipBannerBurst = 1;
			}
			job.lastPipBannerUnscaled = nowUnscaled;
			bool listing = job.pipBannerBurst >= PipBannerBurstListingCount;
			if(listing){
				foreach(var kv in job.fileBytes){
					if(kv.Value == null || kv.Value.Length < 2){ continue; }
					if(kv.Value[0] <= 0 && kv.Value[1] > 0 && kv.Value[1] < PipListingMaxMB){
						kv.Value[0] = kv.Value[1];
					}
				}
			}
			return listing;
		}

		/// <summary>Capture: "~14GB total" is the HF/models step after pip. Drop completed pip rows so the prior is not a grand total.</summary>
		public static void BeginModelsStep(DownloadManager2Job job, double expectedMB){
			if(job == null || expectedMB <= 0){ return; }
			job.fileBytes.Clear();
			job.pendingFileLabel = null;
			job.pipLockLine = 0;
			job.pipLockLineAtFirst = 0;
			job.pipLockFirstUnscaled = -1f;
			job.pipBannerBurst = 0;
			job.pipUnpacking = false;
			job.pipMeterEtaSeconds = -1f;
			job.pipMeterMBps = 0;
			job.expectedTotalMB = expectedMB;
			job.modelsStepPrior = true;
			job.modelsFolderBytesAtStart = -1;
			job.nextModelsSampleUnscaled = 0f;
			job.sawInstallerMeter = false;
			job.lastProgress = 0f;
			job.fileBytes[ModelsFileKey] = new double[] { 0, expectedMB };
		}

		/// <summary>
		/// Fold a lower-bound byte count into the single models row. Capture HF printed names / IncompleteRead
		/// with no tqdm; do not add a second fileBytes key (that would double-count against the ~14GB prior).
		/// </summary>
		public static bool NoteModelsObservedMB(DownloadManager2Job job, double observedMB){
			if(job == null || !job.modelsStepPrior || job.expectedTotalMB <= 0){ return false; }
			if(observedMB < 0){ observedMB = 0; }
			if(!job.fileBytes.TryGetValue(ModelsFileKey, out double[] row) || row == null || row.Length < 2){
				row = new double[] { 0, job.expectedTotalMB };
				job.fileBytes[ModelsFileKey] = row;
			}
			double next = Math.Min(row[1], Math.Max(row[0], observedMB));
			if(next <= row[0]){ return false; }
			row[0] = next;
			return true;
		}

		public static void CompleteModelsStep(DownloadManager2Job job){
			if(job == null || !job.modelsStepPrior || job.expectedTotalMB <= 0){ return; }
			if(!job.fileBytes.TryGetValue(ModelsFileKey, out double[] row) || row == null || row.Length < 2){
				row = new double[] { job.expectedTotalMB, job.expectedTotalMB };
				job.fileBytes[ModelsFileKey] = row;
			} else {
				row[0] = row[1];
			}
			job.sawInstallerMeter = true;
			job.lastProgress = job.FileBytesFraction();
		}

		public static bool LooksLikeModelsReady(string line){
			return !string.IsNullOrWhiteSpace(line)
				&& line.IndexOf("model weights ready", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		public static bool HasIncompleteFileBytes(DownloadManager2Job job){
			if(job == null || job.fileBytes.Count == 0){ return false; }
			foreach(var kv in job.fileBytes){
				if(kv.Value == null || kv.Value.Length < 2){ continue; }
				if(kv.Value[1] > 0 && kv.Value[0] + 0.5 < kv.Value[1]){ return true; }
			}
			return false;
		}

		public static float PipLockProgress01(DownloadManager2Job job){
			if(job == null || job.pipLockLine <= 0 || job.pipLockTotal <= 1){ return -1f; }
			return (float)Math.Min(0.999, (double)job.pipLockLine / job.pipLockTotal);
		}

		/// <summary>
		/// Remaining time for the lockfile resolve: measured seconds/line, or 248 s/line from the capture until two lines exist.
		/// </summary>
		public static bool TryPipLockSecondsLeft(DownloadManager2Job job, float nowUnscaled, out double seconds){
			seconds = 0;
			if(job == null || job.pipLockLine <= 0 || job.pipLockTotal <= job.pipLockLine){ return false; }
			int remain = job.pipLockTotal - job.pipLockLine;
			if(remain <= 0){ return false; }
			int advanced = job.pipLockLine - job.pipLockLineAtFirst;
			float elapsed = nowUnscaled - job.pipLockFirstUnscaled;
			if(advanced > 0 && elapsed >= 30f){
				seconds = remain / (advanced / (double)elapsed);
				return seconds > 0 && !double.IsNaN(seconds) && !double.IsInfinity(seconds);
			}
			if(elapsed >= 30f){
				seconds = remain * PipLockSecondsPerLine;
				return true;
			}
			return false;
		}

		/// <summary>
		/// urllib/HF mid-transfer failure: "IncompleteRead(865828088 bytes read, 1718598832 more expected)".
		/// Good-enough fraction when no live meter was flushed.
		/// </summary>
		public static bool TryParseIncompleteRead(string line, out double doneMB, out double totalMB){
			doneMB = 0; totalMB = 0;
			if(string.IsNullOrWhiteSpace(line)){ return false; }
			var m = System.Text.RegularExpressions.Regex.Match(line,
				@"IncompleteRead\((\d+)\s*bytes read,\s*(\d+)\s*more expected\)",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if(!m.Success){ return false; }
			if(!double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Integer,
				System.Globalization.CultureInfo.InvariantCulture, out double read)){ return false; }
			if(!double.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Integer,
				System.Globalization.CultureInfo.InvariantCulture, out double more)){ return false; }
			const double MB = 1048576d;
			doneMB = read / MB;
			totalMB = (read + more) / MB;
			return totalMB > 0;
		}

		/// <summary>
		/// Short "what is it doing now" label from one command-window line. Null = keep the previous label.
		/// Pack-agnostic. Never returns raw paths, URLs or tracebacks.
		/// </summary>
		public static string ActivityFromLine(string line){
			if(string.IsNullOrWhiteSpace(line)){ return null; }
			string s = line.Trim();
			int meterPct = PercentFromMeterLine(s);
			if(meterPct >= 0){ return "Downloading… ~" + meterPct.ToString() + "%"; }
			if(TryParseIncompleteRead(s, out double incDone, out double incTotal) && incTotal > 0){
				int p = (int)Math.Floor(100.0 * incDone / incTotal);
				return "Downloading… ~" + Math.Max(0, Math.Min(100, p)).ToString() + "%";
			}
			if(s.IndexOf("Fetching", StringComparison.OrdinalIgnoreCase) >= 0
			   && (s.IndexOf("file", StringComparison.OrdinalIgnoreCase) >= 0
			       || s.IndexOf("item", StringComparison.OrdinalIgnoreCase) >= 0)){
				return "Downloading files…";
			}
			if(s.StartsWith("Requirement already satisfied", StringComparison.OrdinalIgnoreCase)){ return null; }
			if(s.StartsWith("Collecting ", StringComparison.OrdinalIgnoreCase)){
				string[] parts = s.Split(' ');
				if(parts.Length >= 2){
					string name = parts[1];
					int cut = name.IndexOfAny(new[] { '=', '<', '>', '[', '+', '!' });
					if(cut > 0){ name = name.Substring(0, cut); }
					if(name.Length > 0){ return "Installing " + name + "…"; }
				}
				return "Installing packages…";
			}
			if(TryParseInstallingCollected(s, out _)){ return "Unpacking packages…"; }
			if(TryParseExpectedTotalMB(s, out _)){ return "Downloading models…"; }
			if(TryParseHfWeightName(s, out string weight)){ return "Downloading " + weight + "…"; }
			if(s.IndexOf("Xet Storage", StringComparison.OrdinalIgnoreCase) >= 0){ return null; }
			if(s.IndexOf("Looking in indexes", StringComparison.OrdinalIgnoreCase) >= 0){ return null; }
			if(s.IndexOf("Retrying in", StringComparison.OrdinalIgnoreCase) >= 0){ return "Download dropped, retrying…"; }
			if(s.IndexOf("model weights ready", StringComparison.OrdinalIgnoreCase) >= 0){ return "Models ready."; }
			if(s.StartsWith("Installing:", StringComparison.OrdinalIgnoreCase)){
				return "Installing extra pieces…";
			}
			if(s.IndexOf("Installation completed", StringComparison.OrdinalIgnoreCase) >= 0){
				return "Install finished.";
			}
			if(s.IndexOf("[INIT]", StringComparison.OrdinalIgnoreCase) >= 0){ return "Loading the 3D model…"; }
			if(s.IndexOf("Local ", StringComparison.OrdinalIgnoreCase) >= 0 && s.IndexOf(" found", StringComparison.OrdinalIgnoreCase) >= 0){
				return "Loading local models…";
			}
			if(LooksLikePipIndexRetry(s)){ return null; }
			if(LooksLikeNetworkFailure(s)){ return "Network problem, retrying…"; }
			if(LooksLikeMissingPackage(s)){ return "Couldn't download a required package."; }
			if(s.IndexOf("Successfully installed", StringComparison.OrdinalIgnoreCase) >= 0){ return "Packages installed."; }
			if(s.IndexOf("Extracting", StringComparison.OrdinalIgnoreCase) >= 0){ return "Unpacking files…"; }
			if(LooksLikeServerRunning(s) || LooksLikeServerStarting(s)){ return "Server starting…"; }
			if(LooksLikePipBootstrap(s)){ return "Installing extra pieces…"; }
			if(LooksLikePythonSetup(s)){ return "Setting up Python…"; }
			return null;
		}

		/// <summary>True after install files are on disk and we are waiting for the server or browser to answer.</summary>
		public static bool IsWaitingForListen(string phase){
			if(string.IsNullOrEmpty(phase)){ return false; }
			return string.Equals(phase, PhaseWaitingPing, StringComparison.OrdinalIgnoreCase)
			    || string.Equals(phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)
			    || string.Equals(phase, PhaseInstallFailedContinued, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Pulse / "Starting the 3D server" only after the vendor actually starts the process.
		/// waiting-for-ping at 30s is still pip/models — do not steal that card.
		/// </summary>
		public static bool ShowListenWaitUi(DownloadManager2Job job){
			if(job == null || !IsWaitingForListen(job.phase)){ return false; }
			return LooksLikeFinalServerStart(job);
		}

		static bool LooksLikeFinalServerStart(DownloadManager2Job job){
			if(job == null){ return false; }
			if(job.sawServerStarting){ return true; }
			string a = job.liveActivity;
			if(string.IsNullOrEmpty(a)){ return false; }
			if(string.Equals(a, "Server starting…", StringComparison.OrdinalIgnoreCase)){ return true; }
			return false;
		}

		/// <summary>
		/// Silent uvicorn (log_level=warning) never prints "Uvicorn running". The SERV port binding
		/// is the same evidence as a start line. Do not mark this when the port was already busy at launch.
		/// </summary>
		public static void NoteListenPortBound(DownloadManager2Job job, bool bound){
			if(job == null || job.listenPortBusyAtLaunch || !bound){ return; }
			job.sawServerStarting = true;
		}

		/// <summary>Phases where the live command-window label may replace the generic status.</summary>
		static bool IsLiveActivityPhase(string phase){
			if(string.IsNullOrEmpty(phase)){ return false; }
			if(phase.StartsWith("failed", StringComparison.OrdinalIgnoreCase)){ return false; }
			return !(string.Equals(phase, PhaseCancelled, StringComparison.OrdinalIgnoreCase)
			      || string.Equals(phase, PhaseReady, StringComparison.OrdinalIgnoreCase)
			      || string.Equals(phase, PhaseBrowserReady, StringComparison.OrdinalIgnoreCase)
			      || string.Equals(phase, PhaseUninstalling, StringComparison.OrdinalIgnoreCase)
			      || string.Equals(phase, PhaseUninstalled, StringComparison.OrdinalIgnoreCase)
			      || string.Equals(phase, PhaseFailed, StringComparison.OrdinalIgnoreCase));
		}

		static string FriendlyPhase(string phase){
			if(string.IsNullOrEmpty(phase) || phase == "idle"){ return "Ready to start."; }
			if(phase == "downloading"){ return "Downloading…"; }
			if(phase == "extracting"){ return "Unpacking files…"; }
			if(string.Equals(phase, PhaseLaunching, StringComparison.OrdinalIgnoreCase)){ return "Starting…"; }
			if(string.Equals(phase, PhaseInstalling, StringComparison.OrdinalIgnoreCase)){ return "Installing extra pieces…"; }
			if(string.Equals(phase, PhaseWaitingPing, StringComparison.OrdinalIgnoreCase)){
				return "Starting the 3D server — this can take a few minutes. This card will say Ready when it answers.";
			}
			if(string.Equals(phase, PhaseWaitingBrowser, StringComparison.OrdinalIgnoreCase)){
				return "Starting the browser app — this can take a few minutes. Not stuck.";
			}
			if(string.Equals(phase, PhaseBrowserReady, StringComparison.OrdinalIgnoreCase)){ return "Running in your browser."; }
			if(string.Equals(phase, PhaseInstallFailedContinued, StringComparison.OrdinalIgnoreCase)){
				return "Setup had a problem, but the script kept going. Waiting for the server…";
			}
			if(string.Equals(phase, PhaseUninstalling, StringComparison.OrdinalIgnoreCase)){
				return "Uninstalling this generator…";
			}
			if(string.Equals(phase, PhaseUninstalled, StringComparison.OrdinalIgnoreCase)){
				return "Removed. Download it again from the catalogue if you need it.";
			}
			return "Working…";
		}

		/// <summary>3D ready is exclusively /ping. Browser ready is listen-only (never SERV). Pip never promotes to ready.</summary>
		public static string NextSpzPhase(
			bool pingOk,
			bool sawInstallFailContinued,
			bool cancelled,
			float elapsedUnscaledSeconds,
			bool firstRun,
			bool stallNoStdoutHidden
		){
			return NextLaunchPhase(
				pingOk,
				sawInstallFailContinued,
				cancelled,
				elapsedUnscaledSeconds,
				firstRun,
				stallNoStdoutHidden,
				servPingGate: true);
		}

		public static string NextLaunchPhase(
			bool listenOk,
			bool sawInstallFailContinued,
			bool cancelled,
			float elapsedUnscaledSeconds,
			bool firstRun,
			bool stallNoStdoutHidden,
			bool servPingGate
		){
			if(cancelled){ return PhaseCancelled; }
			if(listenOk){ return servPingGate ? PhaseReady : PhaseBrowserReady; }
			float ceiling = firstRun ? 10800f : 3600f;
			if(elapsedUnscaledSeconds >= ceiling){ return PhaseFailed; }
			if(stallNoStdoutHidden && elapsedUnscaledSeconds >= 600f){ return PhaseFailed; }
			if(sawInstallFailContinued){ return PhaseInstallFailedContinued; }
			if(elapsedUnscaledSeconds > 30f){
				return servPingGate ? PhaseWaitingPing : PhaseWaitingBrowser;
			}
			return PhaseInstalling;
		}
	}
}
