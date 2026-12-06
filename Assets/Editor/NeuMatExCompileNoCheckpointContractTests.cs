using System;
using System.IO;
using NUnit.Framework;

// NeuMatEx_REV cmp-50: kind=compile is mvp_eval_only and MUST NOT consult the checkpoint probe.
// Guard: the compile branch of AttachFailClosedHost has no probe call, and no probe call shares a line with the compile kind.
public sealed class NeuMatExCompileNoCheckpointContractTests {

	static string JobApiSource() => File.ReadAllText(Path.Combine(UnityEngine.Application.dataPath,
		"_gm/Features/NeuMatEx/NeuMatExJobApi.cs"));

	[Test]
	public void CompileBranch_ContainsNoCheckpointProbeCall() {
		string src = JobApiSource();
		int start = src.IndexOf("if (string.Equals(job.Kind, KindCompile, StringComparison.Ordinal)) {", StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0), "compile branch located");
		int end = src.IndexOf("if (string.Equals(job.Kind, KindExtract, StringComparison.Ordinal)) {", start, StringComparison.Ordinal);
		Assert.That(end, Is.GreaterThan(start), "compile branch ends before the extract branch");
		string block = src.Substring(start, end - start);
		Assert.That(block, Does.Not.Contain("TryConsult"));
		Assert.That(block, Does.Not.Contain("CheckpointProbe"));
	}

	[Test]
	public void NoConsultLine_MentionsTheCompileKind() {
		foreach (string line in JobApiSource().Split('\n')) {
			if (!line.Contains("TryConsult")) continue;
			Assert.That(line, Does.Not.Contain("KindCompile"), line.Trim());
		}
	}

	[Test]
	public void Source_JobApi_NeverSetsInferComplete_OrNamesHuggingFace() {
		string src = JobApiSource();
		Assert.That(src, Does.Not.Contain("InferComplete = true"));
		Assert.That(src, Does.Not.Contain("huggingface"));
	}
}
