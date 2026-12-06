using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz.NeuMatEx;

public sealed class NeuMatExViewportTextureProbeContractTests {

	[TearDown]
	public void TearDown() {
		NeuMatExViewportTextureProbe.Clear();
	}

	[Test]
	public void NoTexture_CurrentViewportPlan_IsNone() {
		NeuMatExViewportTextureProbe.Clear();
		NeuMatExViewportBindPlan plan = NeuMatExAddonManagerChrome.CurrentViewportPlan();
		Assert.That(plan.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeNone));
		Assert.That(plan.ClaimsNeuralPathTrace, Is.False);
		Assert.That(NeuMatExViewportTextureProbe.TryPick(out _, out string mode), Is.False);
		Assert.That(mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeNone));
	}

	[Test]
	public void BaseColorOnly_PlanIsBaseColor() {
		var tex = new Texture2D(2, 2);
		NeuMatExViewportTextureProbe.BaseColor = tex;
		NeuMatExViewportBindPlan plan = NeuMatExAddonManagerChrome.CurrentViewportPlan();
		Assert.That(plan.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeBaseColor));
		Assert.That(plan.Caption, Is.EqualTo(NeuMatExViewportBindPlan.CaptionBaseColor));
		Assert.That(NeuMatExViewportTextureProbe.TryPick(out Texture2D picked, out string mode), Is.True);
		Assert.That(picked, Is.SameAs(tex));
		Assert.That(mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeBaseColor));
		Object.DestroyImmediate(tex);
	}

	[Test]
	public void WorkerPreview_WinsOverBaseColor() {
		var preview = new Texture2D(2, 2);
		var baseColor = new Texture2D(2, 2);
		NeuMatExViewportTextureProbe.WorkerPreview = preview;
		NeuMatExViewportTextureProbe.BaseColor = baseColor;
		NeuMatExViewportBindPlan plan = NeuMatExAddonManagerChrome.CurrentViewportPlan();
		Assert.That(plan.Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeWorkerPreview));
		Assert.That(plan.ClaimsNeuralPathTrace, Is.False);
		Assert.That(NeuMatExViewportTextureProbe.TryPick(out Texture2D picked, out _), Is.True);
		Assert.That(picked, Is.SameAs(preview));
		Object.DestroyImmediate(preview);
		Object.DestroyImmediate(baseColor);
	}

	[Test]
	public void DestroyedTexture_CountsAsAbsent() {
		var tex = new Texture2D(2, 2);
		NeuMatExViewportTextureProbe.BaseColor = tex;
		Object.DestroyImmediate(tex);
		Assert.That(NeuMatExViewportTextureProbe.HasBaseColor, Is.False);
		Assert.That(NeuMatExAddonManagerChrome.CurrentViewportPlan().Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeNone));
	}

	[Test]
	public void ApplyToRenderer_NullRenderer_ReturnsFalse() {
		var tex = new Texture2D(2, 2);
		NeuMatExViewportTextureProbe.BaseColor = tex;
		Assert.That(NeuMatExViewportTextureProbe.TryApplyToRenderer(null), Is.False);
		Object.DestroyImmediate(tex);
	}

	[Test]
	public void ApplyToRenderer_NoTexture_ChangesNothing() {
		var go = new GameObject("NeuMatExProbeNoTex");
		try {
			var r = go.AddComponent<MeshRenderer>();
			Assert.That(NeuMatExViewportTextureProbe.TryApplyToRenderer(r), Is.False);
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			Assert.That(block.GetTexture("_BaseMap"), Is.Null);
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void ApplyToRenderer_WithTexture_SetsPropertyBlockNotSharedMaterial() {
		var go = new GameObject("NeuMatExProbeTex");
		var tex = new Texture2D(2, 2);
		try {
			var r = go.AddComponent<MeshRenderer>();
			r.sharedMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Hidden/InternalErrorShader"));
			Texture before = r.sharedMaterial.mainTexture;
			NeuMatExViewportTextureProbe.BaseColor = tex;
			Assert.That(NeuMatExViewportTextureProbe.TryApplyToRenderer(r), Is.True);
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			Assert.That(block.GetTexture("_BaseMap"), Is.SameAs(tex));
			Assert.That(r.sharedMaterial.mainTexture, Is.SameAs(before), "shared material must not be mutated");
		} finally {
			Object.DestroyImmediate(go);
			Object.DestroyImmediate(tex);
		}
	}

	[Test]
	public void Source_Probe_NeverAllocatesStandInTexture() {
		string path = Path.Combine(UnityEngine.Application.dataPath, "_gm/Features/NeuMatEx/NeuMatExViewportTextureProbe.cs");
		string src = File.ReadAllText(path);
		Assert.That(src.Contains("new Texture2D("), Is.False, "probe must never allocate a stand-in texture");
	}

	[Test]
	public void ApplyToSelected_NoSelectionOrNoTexture_AppliesNothing() {
		var go = new GameObject("NeuMatExSelProbe");
		try {
			var r = go.AddComponent<MeshRenderer>();
			var list = new System.Collections.Generic.List<Renderer> { r };
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(null), Is.EqualTo(0));
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(list), Is.EqualTo(0), "no texture => no bind");
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void ApplyToSelected_RealTextureAndRenderer_BindsOnce() {
		var go = new GameObject("NeuMatExSelProbe2");
		var tex = new Texture2D(2, 2);
		try {
			var r = go.AddComponent<MeshRenderer>();
			NeuMatExViewportTextureProbe.BaseColor = tex;
			var list = new System.Collections.Generic.List<Renderer> { r };
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(list), Is.EqualTo(1));
		} finally {
			Object.DestroyImmediate(go);
			Object.DestroyImmediate(tex);
		}
	}

}
