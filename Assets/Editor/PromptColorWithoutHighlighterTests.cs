using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Typing recolors through the noun highlighter. A missing highlighter used to throw in LateUpdate.
/// </summary>
public sealed class PromptColorWithoutHighlighterTests {

	[Test]
	public void ColorText_KeepsPlainPromptWhenHighlighterIsMissing() {
		SD_Prompt_NounHighlighter previousHighlighter = SD_Prompt_NounHighlighter.instance;
		StableDiffusion_Prompts_UI previousUi = StableDiffusion_Prompts_UI.instance;
		var host = new GameObject("tmp_prompt_color");
		try {
			SetStaticInstance(typeof(SD_Prompt_NounHighlighter), null);
			var input = MakeInput(host.transform);
			input.text = "red door";
			var toggleGo = new GameObject("Preset");
			toggleGo.transform.SetParent(host.transform, false);
			var toggle = toggleGo.AddComponent<Toggle>();
			toggle.isOn = true;

			var ui = host.AddComponent<PromptColorProbe>();
			Assert.That(ui, Is.Not.Null);
			var prompts = new List<string> { "" };
			ui.Arm(input, new List<Toggle> { toggle }, prompts);

			MethodInfo color = typeof(TextPrompts_UI).GetMethod(
				"ColorText", BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.That(color, Is.Not.Null);
			color.Invoke(ui, new object[] { true });

			Assert.That(prompts[0], Is.EqualTo("red door"));
			Assert.That(input.text, Is.EqualTo("red door"));
		} finally {
			Object.DestroyImmediate(host);
			SetStaticInstance(typeof(SD_Prompt_NounHighlighter), previousHighlighter);
			SetStaticInstance(typeof(StableDiffusion_Prompts_UI), previousUi);
		}
	}

	static void SetStaticInstance(System.Type type, Object value) {
		PropertyInfo prop = type.GetProperty("instance", BindingFlags.Static | BindingFlags.Public);
		Assert.That(prop, Is.Not.Null);
		prop.GetSetMethod(true).Invoke(null, new object[] { value });
	}

	static TMP_InputField MakeInput(Transform parent) {
		var fieldGo = new GameObject("Positive");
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

sealed class PromptColorProbe : StableDiffusion_Prompts_UI {
	public void Arm(TMP_InputField positive, List<Toggle> toggles, List<string> prompts) {
		_positive_input = positive;
		_positive_presetToggles = toggles;
		_positive_prompts = prompts;
	}
}
