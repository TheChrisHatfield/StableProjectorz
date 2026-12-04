using System;
using System.Collections.Generic;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Persistence for user-reordered CommandRibbon tabs (Art / Mesh / ControlNet / Paint / add-ons).
	/// Dragging defaults on for new installs (missing prefs key); existing installs keep the stored value.
	/// Order is stored as lowercase <see cref="TabsGroupElem_UI.title"/> keys so add-on tabs (<c>addon_&lt;id&gt;</c>) survive restarts.
	/// </summary>
	public static class RibbonTabOrder_Prefs {
		public const string PREF_DYNAMIC_TAB_MOVEMENT = "ui_dynamicTabMovement";
		public const string PREF_TAB_ORDER = "ui_ribbonTabOrder";
		public const char ORDER_SEPARATOR = '|';

		/// <summary>On for new installs (missing PlayerPrefs key). Existing installs keep the stored 0/1.</summary>
		public static bool IsDynamicTabMovementEnabled()
			=> PlayerPrefs.GetInt(PREF_DYNAMIC_TAB_MOVEMENT, 1) == 1;

		public static void SetDynamicTabMovementEnabled(bool enabled) {
			PlayerPrefs.SetInt(PREF_DYNAMIC_TAB_MOVEMENT, enabled ? 1 : 0);
			PlayerPrefs.Save();
		}

		public static bool HasSavedOrder()
			=> LoadOrder().Count > 0;

		/// <summary>Saved tab keys, first to last. Empty when the user never saved an order.</summary>
		public static List<string> LoadOrder() {
			var result = new List<string>();
			string raw = PlayerPrefs.GetString(PREF_TAB_ORDER, "");
			if (string.IsNullOrEmpty(raw)) return result;
			foreach (var part in raw.Split(ORDER_SEPARATOR)) {
				string key = NormalizeKey(part);
				if (key.Length == 0 || result.Contains(key)) continue;
				result.Add(key);
			}
			return result;
		}

		public static void SaveOrder(IEnumerable<string> tabKeys) {
			if (tabKeys == null) return;
			var keys = new List<string>();
			foreach (var k in tabKeys) {
				string key = NormalizeKey(k);
				if (key.Length == 0 || keys.Contains(key)) continue;
				keys.Add(key);
			}
			if (keys.Count == 0) {
				ClearOrder();
				return;
			}
			PlayerPrefs.SetString(PREF_TAB_ORDER, string.Join(ORDER_SEPARATOR.ToString(), keys));
			PlayerPrefs.Save();
		}

		public static void ClearOrder() {
			PlayerPrefs.DeleteKey(PREF_TAB_ORDER);
			PlayerPrefs.Save();
		}

		/// <summary>Tab key used for persistence: trimmed, lowercase title (separator stripped so keys cannot corrupt the list).</summary>
		public static string NormalizeKey(string title) {
			if (string.IsNullOrEmpty(title)) return "";
			string key = title.Trim().ToLowerInvariant();
			if (key.IndexOf(ORDER_SEPARATOR) >= 0)
				key = key.Replace(ORDER_SEPARATOR.ToString(), "");
			return key;
		}

		/// <summary>
		/// Built-in tabs keep their relative order at the front; add-on tabs (<c>addon_*</c>) keep
		/// theirs at the back. Used when the user has not saved a ribbon order so Art / Mesh /
		/// ControlNet / Paint stay the first things on the strip.
		/// </summary>
		public static List<T> ParkAddonTabsAtEnd<T>(IList<T> current, Func<T, string> keyOf) {
			var builtIn = new List<T>();
			var addons = new List<T>();
			if (current == null) return builtIn;
			for (int i = 0; i < current.Count; i++) {
				string key = NormalizeKey(keyOf != null ? keyOf(current[i]) : null);
				if (AddonRibbonIntegration.IsAddonTabId(key))
					addons.Add(current[i]);
				else
					builtIn.Add(current[i]);
			}
			builtIn.AddRange(addons);
			return builtIn;
		}

		/// <summary>
		/// Desired tab order: saved keys first (in saved order), then any tab the save does not know about
		/// (new built-in tab, freshly enabled add-on) in its current relative order.
		/// </summary>
		public static List<T> MergeWithSavedOrder<T>(IList<T> current, Func<T, string> keyOf, IList<string> savedOrder) {
			var result = new List<T>();
			if (current == null) return result;
			if (savedOrder == null || savedOrder.Count == 0) {
				for (int i = 0; i < current.Count; i++) result.Add(current[i]);
				return result;
			}
			var taken = new bool[current.Count];
			foreach (var savedKey in savedOrder) {
				string want = NormalizeKey(savedKey);
				if (want.Length == 0) continue;
				for (int i = 0; i < current.Count; i++) {
					if (taken[i]) continue;
					if (NormalizeKey(keyOf != null ? keyOf(current[i]) : null) != want) continue;
					taken[i] = true;
					result.Add(current[i]);
					break;
				}
			}
			for (int i = 0; i < current.Count; i++) {
				if (taken[i]) continue;
				result.Add(current[i]);
			}
			return result;
		}
	}
}//end namespace
