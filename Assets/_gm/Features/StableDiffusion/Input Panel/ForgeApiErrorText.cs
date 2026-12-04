using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace spz {

	/// <summary>
	/// Turns Forge / A1111 HTTP error bodies into a short status line.
	/// Forge extras often returns
	/// <c>{"error":"AssertionError","detail":"","body":"","message":"could not find upscaler named …"}</c>
	/// which is unreadable if dumped raw.
	/// </summary>
	public static class ForgeApiErrorText {

		const int MaxStatusChars = 480;
		static readonly Regex UpscalerMissing = new Regex(
			@"could not find upscaler named\s+(.+?)\s*$",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		public static string MissingUpscalerAdvice(string upscalerName) {
			string shown = string.IsNullOrWhiteSpace(upscalerName) ? "(unnamed)" : upscalerName.Trim().Trim('"');
			return "Couldn't find upscaler \"" + shown
				+ "\". Pick one from the Upscalers dropdown that Forge actually lists, or install Real-ESRGAN 4x+ in Forge.";
		}

		public static string FormatForStatus(string raw) {
			if (string.IsNullOrEmpty(raw)) return "";
			string s = raw.Trim();
			if (s.StartsWith("<", StringComparison.Ordinal)
				|| s.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0)
				return "[Forge HTML error — often CUDA OOM or a server crash. Check the Forge console.]";

			string interpreted = TryInterpretJson(s);
			if (!string.IsNullOrEmpty(interpreted))
				return Truncate(interpreted);

			string mappedPlain = MapKnown(s, errorKind: null);
			if (!string.IsNullOrEmpty(mappedPlain))
				return Truncate(mappedPlain);

			return Truncate(s);
		}

		public static string FromFields(string error, string detail, string message, string body = null) {
			string mapped = MapKnown(FirstNonEmpty(message, detail, body), error);
			if (!string.IsNullOrEmpty(mapped))
				return Truncate(mapped);
			string text = FirstNonEmpty(message, detail, body);
			if (!string.IsNullOrEmpty(text))
				return Truncate(PreferHumanText(text, error));
			if (!string.IsNullOrEmpty(error))
				return Truncate("Forge failed (" + error + "). Check the Forge console for the traceback.");
			return "";
		}

		static string TryInterpretJson(string s) {
			if (s.Length < 2) return null;
			char c0 = s[0];
			if (c0 != '{' && c0 != '[') return null;
			try {
				JToken token = JToken.Parse(s);
				if (token is JArray arr)
					return FlattenDetail(arr);
				if (!(token is JObject obj))
					return null;

				string message = FirstNonEmpty(
					TokenText(obj["message"]),
					TokenText(obj["msg"]),
					FlattenDetail(obj["detail"]),
					FlattenDetail(obj["errors"]),
					TokenText(obj["body"]));
				string errorKind = TokenText(obj["error"]);
				string mapped = MapKnown(message, errorKind);
				if (!string.IsNullOrEmpty(mapped))
					return mapped;
				if (!string.IsNullOrEmpty(message))
					return PreferHumanText(message, errorKind);
				if (!string.IsNullOrEmpty(errorKind))
					return "Forge failed (" + errorKind + "). Check the Forge console for the traceback.";
				return null;
			} catch {
				return null;
			}
		}

		static string MapKnown(string message, string errorKind) {
			if (string.IsNullOrEmpty(message)) return null;
			Match m = UpscalerMissing.Match(message.Trim());
			if (m.Success)
				return MissingUpscalerAdvice(m.Groups[1].Value);
			string low = message.ToLowerInvariant();
			if (low.Contains("outofmemory") || low.Contains("cuda out of memory") || low.Contains("cudaoom"))
				return "GPU out of memory. Restart Forge, then retry at a smaller size.";
			_ = errorKind;
			return null;
		}

		static string PreferHumanText(string message, string errorKind) {
			if (string.IsNullOrEmpty(message))
				return message;
			string trimmed = message.Trim();
			if (LooksLikeExceptionTypeOnly(errorKind)
				&& LooksLikeExceptionTypeOnly(trimmed)
				&& string.Equals(errorKind.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
				return "Forge failed (" + trimmed + "). Check the Forge console for the traceback.";
			return trimmed;
		}

		static bool LooksLikeExceptionTypeOnly(string errorKind) {
			if (string.IsNullOrWhiteSpace(errorKind)) return false;
			string k = errorKind.Trim();
			if (k.IndexOf(' ') >= 0) return false;
			return k.EndsWith("Error", StringComparison.Ordinal)
				|| k.EndsWith("Exception", StringComparison.Ordinal);
		}

		static string FlattenDetail(JToken token) {
			if (token == null || token.Type == JTokenType.Null) return null;
			if (token.Type == JTokenType.String) {
				string t = token.Value<string>();
				return string.IsNullOrWhiteSpace(t) ? null : t.Trim();
			}
			if (token is JArray arr) {
				var parts = new List<string>(arr.Count);
				for (int i = 0; i < arr.Count; i++) {
					JToken item = arr[i];
					if (item is JObject o) {
						string one = FirstNonEmpty(TokenText(o["msg"]), TokenText(o["message"]), TokenText(o["detail"]));
						if (!string.IsNullOrEmpty(one))
							parts.Add(one);
					} else if (item.Type == JTokenType.String) {
						string t = item.Value<string>();
						if (!string.IsNullOrWhiteSpace(t))
							parts.Add(t.Trim());
					}
				}
				if (parts.Count == 0) return null;
				return string.Join("; ", parts);
			}
			if (token is JObject obj)
				return FirstNonEmpty(TokenText(obj["msg"]), TokenText(obj["message"]), TokenText(obj["detail"]));
			return null;
		}

		static string TokenText(JToken token) {
			if (token == null || token.Type == JTokenType.Null) return null;
			if (token.Type == JTokenType.String) {
				string t = token.Value<string>();
				return string.IsNullOrWhiteSpace(t) ? null : t.Trim();
			}
			if (token.Type == JTokenType.Object || token.Type == JTokenType.Array)
				return FlattenDetail(token);
			return null;
		}

		static string FirstNonEmpty(params string[] parts) {
			if (parts == null) return null;
			for (int i = 0; i < parts.Length; i++) {
				if (!string.IsNullOrWhiteSpace(parts[i]))
					return parts[i].Trim();
			}
			return null;
		}

		static string Truncate(string s) {
			if (string.IsNullOrEmpty(s)) return "";
			if (s.Length <= MaxStatusChars) return s;
			return s.Substring(0, MaxStatusChars) + "…";
		}
	}
}
