using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz.NeuMatEx;

public sealed class NeuMatExObsPathsContractTests {

	[Test]
	public void ObsFileName_ValidInputs_ProduceStableName() {
		Assert.That(NeuMatExObsPaths.ObsFileName("abc123", 3, "rgb"), Is.EqualTo("obs_abc123_v03_rgb.png"));
		Assert.That(NeuMatExObsPaths.ObsFileName("abc123", 22, "normals"), Is.EqualTo("obs_abc123_v22_normals.png"));
	}

	[Test]
	public void ObsFileName_GuidJobId_Accepted() {
		Assert.That(NeuMatExObsPaths.ObsFileName("3f2a9c1e-44bd-4e8a-9b7c-0a1b2c3d4e5f", 0, "rgb"),
			Is.EqualTo("obs_3f2a9c1e-44bd-4e8a-9b7c-0a1b2c3d4e5f_v00_rgb.png"));
	}

	// t9 loop 33: in .NET, '$' also matches before a trailing newline, so a job id with a final newline passed the
	// pattern. The name must be refused, not built with a newline in it.
	[Test]
	public void Q_Loop33_TrailingNewlineJobId_Rejected() {
		Assert.That(NeuMatExObsPaths.ObsFileName("abc123\n", 0, "rgb"), Is.Null);
	}

	[Test]
	public void ObsFileName_PathTraversalJobId_Rejected() {
		Assert.That(NeuMatExObsPaths.ObsFileName("../evil", 0, "rgb"), Is.Null);
		Assert.That(NeuMatExObsPaths.ObsFileName("a/b", 0, "rgb"), Is.Null);
		Assert.That(NeuMatExObsPaths.ObsFileName("", 0, "rgb"), Is.Null);
		Assert.That(NeuMatExObsPaths.ObsFileName(null, 0, "rgb"), Is.Null);
	}

	[Test]
	public void ObsFileName_BadChannelOrViewIndex_Rejected() {
		Assert.That(NeuMatExObsPaths.ObsFileName("abc", 0, "base64"), Is.Null);
		Assert.That(NeuMatExObsPaths.ObsFileName("abc", -1, "rgb"), Is.Null);
		Assert.That(NeuMatExObsPaths.ObsFileName("abc", 23, "rgb"), Is.Null);
	}

	[Test]
	public void ObsFilePath_UnderProjectNeuMatExObsFolder() {
		string proj = Path.Combine("P", "NeuMatEx");
		string path = NeuMatExObsPaths.ObsFilePath(proj, "abc", 0, "rgb");
		Assert.That(path, Is.Not.Null);
		Assert.That(path, Does.Contain(Path.Combine("NeuMatEx", "obs")));
		Assert.That(Path.GetFileName(path), Is.EqualTo("obs_abc_v00_rgb.png"));
	}

	[Test]
	public void InlinePayload_SixTwoKFramesBase64_DoesNotFit() {
		// six 2048x2048 RGBA frames, base64 expands raw bytes by 4/3
		long raw = 2048L * 2048L * 4L * 6L;
		long b64 = raw * 4 / 3;
		Assert.That(NeuMatExObsPaths.InlinePayloadFits(b64), Is.False);
	}

	[Test]
	public void InlinePayload_SmallFits_NegativeRejected() {
		Assert.That(NeuMatExObsPaths.InlinePayloadFits(1024), Is.True);
		Assert.That(NeuMatExObsPaths.InlinePayloadFits(-1), Is.False);
	}

	[Test]
	public void Source_NoBase64Encoding_InObsPaths() {
		string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
		string src = File.ReadAllText(Path.Combine(root, "Assets", "_gm", "Features", "NeuMatEx", "NeuMatExObsPaths.cs"));
		Assert.That(src, Does.Not.Contain("ToBase64String"));
	}
}
