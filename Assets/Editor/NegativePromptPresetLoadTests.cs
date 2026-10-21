using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;

/// <summary>
/// Loading a save with more negative presets than the live list used to append that many blank slots.
/// </summary>
public sealed class NegativePromptPresetLoadTests {

	[Test]
	public void Load_CopiesNegativePresetsWithoutPaddingByTheOldListLength() {
		StableDiffusion_Prompts_UI previous = StableDiffusion_Prompts_UI.instance;
		var host = new GameObject("tmp_negative_preset_load");
		var positive = MakeInput(host.transform, "Positive");
		var negative = MakeInput(host.transform, "Negative");
		try {
			var ui = host.AddComponent<NegativePresetLoadProbe>();
			Assert.That(ui, Is.Not.Null, "Prompt UI was destroyed because another instance was already awake.");
			var live = new List<string> { "already-here" };
			ui.Arm(positive, negative, live);

			var saved = new SD_GenSettingsInput_UI {
				positivePrompt = "pos",
				negativePrompt = "neg",
				positivePromptPresets = new List<string>(),
				negativePromptPresets = new List<string> { "a", "b", "c" },
				positivePromptPreset_ix = 0,
				negativePromptPreset_ix = 0
			};

			ui.Load(saved);

			Assert.That(ui.NegativePrompts, Is.EqualTo(new[] { "a", "b", "c" }));
		} finally {
			Object.DestroyImmediate(host);
			SetPromptInstance(previous);
		}
	}

	static void SetPromptInstance(StableDiffusion_Prompts_UI value) {
		PropertyInfo prop = typeof(StableDiffusion_Prompts_UI).GetProperty(
			"instance", BindingFlags.Static | BindingFlags.Public);
		Assert.That(prop, Is.Not.Null);
		prop.GetSetMethod(true).Invoke(null, new object[] { value });
	}

	static TMP_InputField MakeInput(Transform parent, string name) {
		var fieldGo = new GameObject(name);
		fieldGo.transform.SetParent(parent, false);
		var input = fieldGo.AddComponent<TMP_InputField>();
		var textGo = new GameObject("Text");
		textGo.transform.SetParent(fieldGo.transform, false);
		var tmp = textGo.AddComponent<TextMeshProUGUI>();
		input.textComponent = tmp;
		input.text = "";
		return input;
	}
}

sealed class NegativePresetLoadProbe : StableDiffusion_Prompts_UI {
	public void Arm(TMP_InputField positive, TMP_InputField negative, List<string> existingNegative) {
		_positive_input = positive;
		_negative_input = negative;
		_negative_prompts = existingNegative;
		_positive_prompts = new List<string>();
		_positive_presetToggles = null;
	}

	public List<string> NegativePrompts => _negative_prompts;
}
