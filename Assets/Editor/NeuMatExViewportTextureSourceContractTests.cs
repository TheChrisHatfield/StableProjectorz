using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz.NeuMatEx;

public sealed class NeuMatExViewportTextureSourceContractTests {
	string _root;

	[SetUp]
	public void SetUp() {
		_root = Path.Combine(Path.GetTempPath(), "neumatex_tex_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(_root, "NeuMatEx"));
		NeuMatExViewportTextureProbe.Clear();
	}

	[TearDown]
	public void TearDown() {
		NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(null);
		NeuMatExViewportTextureProbe.Clear();
		try { Directory.Delete(_root, true); } catch { }
	}

	[Test]
	public void NoSpz_NoFile_ClearsSlot() {
		Assert.That(NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(null), Does.StartWith("none"));
		Assert.That(NeuMatExViewportTextureProbe.HasWorkerPreview, Is.False);
		string spz = Path.Combine(_root, "p.spz");
		Assert.That(NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(spz), Is.EqualTo("none (no file)"));
		Assert.That(NeuMatExViewportTextureProbe.HasWorkerPreview, Is.False);
	}

	[Test]
	public void UnreadableBytes_Refused_NoTexture() {
		File.WriteAllBytes(Path.Combine(_root, "NeuMatEx", "worker_preview.png"), new byte[] { 1, 2, 3, 4 });
		string s = NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(Path.Combine(_root, "p.spz"));
		Assert.That(s, Is.EqualTo("refused: not a readable image"));
		Assert.That(NeuMatExViewportTextureProbe.HasWorkerPreview, Is.False);
	}

	[Test]
	public void ValidPng_LoadsAsWorkerPreview_ThenRemovedClearsIt() {
		var src = new Texture2D(4, 4, TextureFormat.RGBA32, false);
		try {
			File.WriteAllBytes(Path.Combine(_root, "NeuMatEx", "worker_preview.png"), src.EncodeToPNG());
		} finally {
			UnityEngine.Object.DestroyImmediate(src);
		}
		string spz = Path.Combine(_root, "p.spz");
		string s = NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(spz);
		Assert.That(s, Does.StartWith("loaded"));
		Assert.That(NeuMatExViewportTextureProbe.HasWorkerPreview, Is.True);
		Assert.That(NeuMatExAddonManagerChrome.CurrentViewportPlan().Mode, Is.EqualTo(NeuMatExViewportBindPlan.ModeWorkerPreview));
		File.Delete(Path.Combine(_root, "NeuMatEx", "worker_preview.png"));
		Assert.That(NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(spz), Is.EqualTo("none (no file)"));
		Assert.That(NeuMatExViewportTextureProbe.HasWorkerPreview, Is.False);
	}

	[Test]
	public void BaseColor_FromSelectedRealTexture_NotCopied() {
		var go = new GameObject("NeuMatExBaseSrc");
		var tex = new Texture2D(2, 2);
		try {
			var r = go.AddComponent<MeshRenderer>();
			r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
			r.sharedMaterial.mainTexture = tex;
			Assert.That(NeuMatExViewportTextureSource.BindBaseColorFromSelection(new List<Renderer> { r }), Is.True);
			Assert.That(NeuMatExViewportTextureProbe.BaseColor, Is.SameAs(tex));
		} finally {
			UnityEngine.Object.DestroyImmediate(go);
			UnityEngine.Object.DestroyImmediate(tex);
		}
	}

	[Test]
	public void BaseColor_NoTextureOrNull_BindsNothing() {
		var go = new GameObject("NeuMatExNoTex");
		try {
			var r = go.AddComponent<MeshRenderer>();
			r.sharedMaterial = new Material(Shader.Find("Hidden/InternalErrorShader"));
			r.sharedMaterial.mainTexture = null;
			Assert.That(NeuMatExViewportTextureSource.BindBaseColorFromSelection(new List<Renderer> { r }), Is.False);
			Assert.That(NeuMatExViewportTextureSource.BindBaseColorFromSelection(null), Is.False);
			Assert.That(NeuMatExViewportTextureProbe.HasBaseColor, Is.False);
		} finally {
			UnityEngine.Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void Source_NeverCreatesStandInWithoutFile() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, "_gm/Features/NeuMatEx/NeuMatExViewportTextureSource.cs"));
		// The only allocation is the decode target, created after the file exists.
		Assert.That(src.Contains("new Texture2D(2, 2"), Is.True);
		Assert.That(src.IndexOf("File.Exists(file)", StringComparison.Ordinal) < src.IndexOf("new Texture2D(2, 2", StringComparison.Ordinal), Is.True);
	}

	[Test]
	public void Q12_StaleBaseColor_ClearedWhenNewSelectionHasNoTexture() {
		var go = new GameObject("NeuMatExStaleBC");
		var tex = new Texture2D(2, 2);
		try {
			var withTex = go.AddComponent<MeshRenderer>();
			withTex.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
			withTex.sharedMaterial.mainTexture = tex;
			Assert.That(NeuMatExViewportTextureSource.BindBaseColorFromSelection(new List<Renderer> { withTex }), Is.True);
			var bare = new GameObject("NeuMatExBare").AddComponent<MeshRenderer>();
			try {
				bare.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
				bare.sharedMaterial.mainTexture = null;
				Assert.That(NeuMatExViewportTextureSource.BindBaseColorFromSelection(new List<Renderer> { bare }), Is.False);
				Assert.That(NeuMatExViewportTextureProbe.HasBaseColor, Is.False, "stale base color must not survive");
			} finally {
				UnityEngine.Object.DestroyImmediate(bare.gameObject);
			}
		} finally {
			UnityEngine.Object.DestroyImmediate(go);
			UnityEngine.Object.DestroyImmediate(tex);
		}
	}

	[Test]
	public void Q12_ReleaseWorkerPreview_ClearsPropertyBlockBeforeDestroy() {
		var root = Path.Combine(Path.GetTempPath(), "neumatex_q12_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(root, "NeuMatEx"));
		var src = new Texture2D(4, 4, TextureFormat.RGBA32, false);
		var go = new GameObject("NeuMatExQ12Bound");
		try {
			File.WriteAllBytes(Path.Combine(root, "NeuMatEx", "worker_preview.png"), src.EncodeToPNG());
			string spz = Path.Combine(root, "p.spz");
			Assert.That(NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(spz), Does.StartWith("loaded"));
			var r = go.AddComponent<MeshRenderer>();
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(new List<Renderer> { r }), Is.EqualTo(1));
			Texture preview = NeuMatExViewportTextureProbe.WorkerPreview;
			NeuMatExViewportTextureSource.LoadWorkerPreviewBeside(null);
			var block = new MaterialPropertyBlock();
			r.GetPropertyBlock(block);
			Assert.That(block.GetTexture("_BaseMap"), Is.Not.SameAs(preview), "no dangling reference after release");
		} finally {
			UnityEngine.Object.DestroyImmediate(go);
			UnityEngine.Object.DestroyImmediate(src);
			try { Directory.Delete(root, true); } catch { }
		}
	}

	[Test]
	public void Q12_RebindToNewSelection_ClearsOldRendererBlock() {
		var a = new GameObject("NeuMatExOldSel").AddComponent<MeshRenderer>();
		var b = new GameObject("NeuMatExNewSel").AddComponent<MeshRenderer>();
		var tex = new Texture2D(2, 2);
		try {
			NeuMatExViewportTextureProbe.BaseColor = tex;
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(new List<Renderer> { a }), Is.EqualTo(1));
			NeuMatExViewportTextureProbe.BaseColor = null;
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(new List<Renderer> { b }), Is.EqualTo(0));
			var block = new MaterialPropertyBlock();
			a.GetPropertyBlock(block);
			Assert.That(block.GetTexture("_BaseMap"), Is.Not.SameAs(tex), "deselected renderer must be cleared");
		} finally {
			UnityEngine.Object.DestroyImmediate(a.gameObject);
			UnityEngine.Object.DestroyImmediate(b.gameObject);
			UnityEngine.Object.DestroyImmediate(tex);
		}
	}

	[Test]
	public void Q12b_ClearBindings_KeepsMeshOwnerValues() {
		var go = new GameObject("NeuMatExKeepMeshId");
		var tex = new Texture2D(2, 2);
		try {
			var r = go.AddComponent<MeshRenderer>();
			var owner = new MaterialPropertyBlock();
			owner.SetVector("_UniqueMeshID", new Vector4(0.25f, 0.5f, 0.75f, 1f));
			r.SetPropertyBlock(owner);
			NeuMatExViewportTextureProbe.BaseColor = tex;
			Assert.That(NeuMatExViewportTextureProbe.ApplyToSelected(new System.Collections.Generic.List<Renderer> { r }), Is.EqualTo(1));
			NeuMatExViewportTextureProbe.ApplyToSelected(null);
			var after = new MaterialPropertyBlock();
			r.GetPropertyBlock(after);
			Assert.That(after.GetVector("_UniqueMeshID"), Is.EqualTo(new Vector4(0.25f, 0.5f, 0.75f, 1f)), "mesh owner id must survive our clear");
			Assert.That(after.GetTexture("_BaseMap"), Is.Not.SameAs(tex));
		} finally {
			UnityEngine.Object.DestroyImmediate(go);
			UnityEngine.Object.DestroyImmediate(tex);
		}
	}

}
