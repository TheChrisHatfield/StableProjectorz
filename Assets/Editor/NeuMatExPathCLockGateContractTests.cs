using System;
using System.IO;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-54: the job-API path_c_three_net_train bind uses LockGate, which builds no decoder. CreateTable5
// stays out of the bind path, and train (Run) is never reached from the job API. Nothing here sets Success or InferComplete.
public sealed class NeuMatExPathCLockGateContractTests {

	static NeuMatExPathCThreeNetJob Job() => new NeuMatExPathCThreeNetJob {
		Kind = NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain,
		Profile = NeuMatExPathCThreeNetTrain.ProfilePathC,
		DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5,
		Corpus = NeuMatExPathCThreeNetTrain.CorpusTable4Coupled,
		Seed = 21
	};

	static string Src(string relative) =>
		File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath, relative));

	[Test]
	public void LockGate_PassesWithoutBuildingDecoder() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockGate(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Stage, Is.EqualTo("bind"));
		Assert.That(r.TrainComplete, Is.False);
		Assert.That(r.Decoder, Is.Null, "bind gate builds no CreateTable5 stand-in");
	}

	[Test]
	public void LockGate_StillRefusesBadGates() {
		NeuMatExPathCThreeNetJob job = Job();
		job.Profile = "mvp";
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockGate(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void LockLayout_StillBuildsTrainInitDecoder() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Decoder, Is.Not.Null, "train path (Run) still gets its init decoder from LockLayout");
		Assert.That(r.TrainComplete, Is.False);
	}

	[Test]
	public void Source_LockGateBody_HasNoCreateTable5() {
		string src = Src("_gm/Features/NeuMatEx/NeuMatExPathCThreeNetTrain.cs");
		int start = src.IndexOf("public static NeuMatExPathCThreeNetResult LockGate(", StringComparison.Ordinal);
		int end = src.IndexOf("public static void RequireTrainComplete(", StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(start));
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Not.Contain("CreateTable5("), "no decoder construction call in the bind gate");
	}

	[Test]
	public void Source_JobApiPathCBind_UsesLockGate_NoTrainNoStandIn() {
		string src = Src("_gm/Features/NeuMatEx/NeuMatExJobApi.cs");
		Assert.That(src, Does.Contain("NeuMatExPathCThreeNetTrain.LockGate(new NeuMatExPathCThreeNetJob {"));
		Assert.That(src, Does.Not.Contain("NeuMatExPathCThreeNetTrain.Run("));
		Assert.That(src, Does.Not.Contain("CreateTable5"));
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		// The only ApplyHostResult(job, true, ...) call sits behind ApplyBindOrInference's inference flag.
		int okCalls = System.Text.RegularExpressions.Regex.Matches(src, @"ApplyHostResult\(job, true,").Count;
		Assert.That(okCalls, Is.EqualTo(1));
	}
}
