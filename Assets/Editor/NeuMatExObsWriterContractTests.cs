using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-53 (live pixel dump): fail closed. No live view source is wired, so nothing is written.
// Null or uncreated RTs refuse the whole dump. export_view_textures stays refused. No inline base64. Flags stay false.
public sealed class NeuMatExObsWriterContractTests {

	string root;
	string spz;
	string folder;

	[SetUp]
	public void Setup() {
		root = Path.Combine(Path.GetTempPath(), "neumatex-obswriter-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
		spz = Path.Combine(root, "Hero.spz");
		File.WriteAllText(spz, "{}");
		folder = Path.Combine(root, NeuMatExSessionPersist.ProjectFolderName);
	}

	[TearDown]
	public void Teardown() {
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	[Test]
	public void NoLiveSource_RefusesWithReason() {
		Assert.That(NeuMatExObsWriter.TryGetLiveViewRts(6, out RenderTexture[] rts, out string err), Is.False);
		Assert.That(err, Does.Not.Contain("_viewCam_RT_ref"));
		Assert.That(rts, Is.Null);
		Assert.That(err, Does.Contain("UserCameras_MGR null"));
	}

	[Test]
	public void Dump_NoProject_RefusesAndWritesNothing() {
		Assert.That(NeuMatExObsWriter.TryDumpForJob(null, "00000000-0000-0000-0000-000000000001", 6, out string err), Is.False);
		Assert.That(err, Does.Contain("no project"));
	}

	[Test]
	public void Dump_ProjectButNoLiveSource_WritesNoFiles() {
		Assert.That(NeuMatExObsWriter.TryDumpForJob(spz, "00000000-0000-0000-0000-000000000002", 6, out string err), Is.False);
		Assert.That(err, Does.Contain("UserCameras_MGR null"));
		Assert.That(Directory.Exists(folder), Is.False, "no obs folder or fake files when nothing can be rendered");
	}

	[Test]
	public void Dump_ViewCountOutsideOneToSix_IsRefused() {
		Assert.That(NeuMatExObsWriter.TryDumpForJob(spz, "j", 0, out string zero), Is.False);
		Assert.That(zero, Does.Contain("1 to 6"));
		Assert.That(NeuMatExObsWriter.TryDumpForJob(spz, "j", 7, out string seven), Is.False);
		Assert.That(seven, Does.Contain("1 to 6"));
	}

	[Test]
	public void TryWriteAll_NullOrEmptyArray_RefusesWithoutFiles() {
		Assert.That(NeuMatExObsWriter.TryWriteAll(folder, "j", null, out string e1), Is.False);
		Assert.That(e1, Does.Contain("fail closed"));
		Assert.That(NeuMatExObsWriter.TryWriteAll(folder, "j", new RenderTexture[0], out _), Is.False);
		Assert.That(Directory.Exists(folder), Is.False);
	}

	[Test]
	public void TryWriteAll_NullRtAnywhere_RefusesWholeDump_NoFilesWritten() {
		var rts = new RenderTexture[3];
		Assert.That(NeuMatExObsWriter.TryWriteAll(folder, "00000000-0000-0000-0000-000000000003", rts, out string err), Is.False);
		Assert.That(err, Does.Contain("null or not created"));
		Assert.That(Directory.Exists(folder), Is.False, "a null RT must refuse before any file is written");
	}

	[Test]
	public void TryWriteAll_UnsafeJobId_IsRefused() {
		var rts = new RenderTexture[1];
		Assert.That(NeuMatExObsWriter.TryWriteAll(folder, "../escape", rts, out string err), Is.False);
		Assert.That(Directory.Exists(folder), Is.False);
		Assert.That(err, Is.Not.Null);
	}

	[Test]
	public void ExportViewTextures_StillRefusedByCapture() {
		var p = new JObject { ["capture_source"] = NeuMatExViewRtCapture.SourceExportViewTextures };
		NeuMatExViewRtCaptureResult r = NeuMatExViewRtCapture.Run(NeuMatExViewRtCapture.FromRpcParams(p, "mvp"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("export_view_textures"));
	}

	[Test]
	public void Source_ObsWriter_RendersEachView_NeverCopiesViewportRt() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExObsWriter.cs"));
		Assert.That(src, Does.Contain("RenderImmediate(rt,"));
		Assert.That(src, Does.Contain("OrbitCaptureHidesExtraViews"));
		Assert.That(src, Does.Not.Contain("_viewCam_RT_ref"), "never copy the viewport composite N times");
	}

	[Test]
	public void Source_ObsWriter_NoBase64_NoFlags_NoRemote() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExObsWriter.cs"));
		Assert.That(src, Does.Not.Contain("ToBase64"));
		Assert.That(src, Does.Not.Contain("base64"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("Success = true"));
		Assert.That(src, Does.Not.Contain("huggingface"));
	}

	[Test]
	public void Source_JobApi_ExtractDumpsBeforeClaim_FromLastSpz() {
		string src = File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
			"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));
		Assert.That(src, Does.Contain("NeuMatExObsWriter.TryDumpForJob(NeuMatExProjectContext.LastSpzPath"));
		// The dump sits in each extract branch, after the sequential claim, like the existing LMRM failures.
		int claim = src.IndexOf("if (!TryClaimSequentialLoad(job, out string seqError)) {", StringComparison.Ordinal);
		int dump = src.IndexOf("NeuMatExObsWriter.TryDumpForJob(", StringComparison.Ordinal);
		Assert.That(claim, Is.GreaterThan(0));
		Assert.That(dump, Is.GreaterThan(claim), "the dump runs after the sequential claim");
	}
}
