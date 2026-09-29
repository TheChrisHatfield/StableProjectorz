using System.IO;
using NUnit.Framework;

/// <summary>
/// Gen3D must not stop/restart an in-flight generate (orphans Hunyuan worker + 503 on second POST).
/// Generate_crtn must wait for the blocking POST after /status completes.
/// </summary>
public sealed class Gen3DStartGenerationBusyContractTests {

	[Test]
	public void StartGeneration_RefusesWhilePipelineActive_DoesNotStopCoroutine() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Generate", "Gen3D_API.cs");
		Assert.That(File.Exists(path), Is.True);
		string src = File.ReadAllText(path);
		int i = src.IndexOf("public void StartGeneration(", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		int end = src.IndexOf("public void GetSupportedOperations(", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("already in progress"));
		Assert.That(body, Does.Not.Contain("StopCoroutine(_gen_or_resume_crtn)"),
			"must not abort the live server job to start another");
	}

	[Test]
	public void GenerateCrtn_WaitsForSubmitAfterPollLoop() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Generate", "Gen3D_API.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("IEnumerator Generate_crtn(", System.StringComparison.Ordinal);
		int end = src.IndexOf("IEnumerator GenerateSubmit_crtn(", i, System.StringComparison.Ordinal);
		string body = src.Substring(i, end - i);
		Assert.That(body, Does.Contain("while (_submit_crtn != null"));
		string submit = src.Substring(end);
		Assert.That(submit, Does.Contain("FormatGen3DHttpError"));
	}
}
