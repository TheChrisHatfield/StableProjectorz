using System;
using System.IO;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV cmp-39: the panel status shows the last bind-lock path, always marked not success.
public sealed class NeuMatExBindStatusContractTests {

	string root;

	[SetUp]
	public void Setup() {
		NeuMatExProjectContext.Clear();
		root = Path.Combine(Path.GetTempPath(), "neumatex-bindstatus-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(root);
	}

	[TearDown]
	public void Teardown() {
		NeuMatExProjectContext.Clear();
		if (Directory.Exists(root)) Directory.Delete(root, true);
	}

	[Test]
	public void BindStatusLine_Empty_WhenNoManifestWritten() {
		Assert.That(NeuMatExAddonManagerChrome.BindStatusLine(), Is.EqualTo(string.Empty));
		Assert.That(NeuMatExAddonManagerChrome.StatusText("head"), Does.Not.Contain("bind-lock"));
	}

	[Test]
	public void BindStatusLine_ShowsPath_AlwaysNotSuccess() {
		NeuMatExProjectContext.SetLastBindManifest("C:/proj/NeuMatEx/extract_mvp_bind.json");
		string line = NeuMatExAddonManagerChrome.BindStatusLine();
		Assert.That(line, Does.Contain("C:/proj/NeuMatEx/extract_mvp_bind.json"));
		Assert.That(line, Does.Contain("not success"));
		Assert.That(line, Does.Not.Contain("success:"));
	}

	[Test]
	public void StatusText_AppendsBindLine_AfterViewportLine() {
		NeuMatExProjectContext.SetLastBindManifest("C:/proj/NeuMatEx/tto_mvp_bind.json");
		string text = NeuMatExAddonManagerChrome.StatusText("head");
		int viewport = text.IndexOf("viewport:", StringComparison.Ordinal);
		int bind = text.IndexOf("bind-lock written", StringComparison.Ordinal);
		Assert.That(viewport, Is.GreaterThanOrEqualTo(0));
		Assert.That(bind, Is.GreaterThan(viewport));
	}

	[Test]
	public void WriteManifest_UpdatesLastBindManifestPath() {
		var job = new NeuMatExSessionPersistJob { ProjectOpen = true, ProjectNeuMatExFolder = root };
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.WriteManifest(job, "generate_path_c_bind.json", "{}");
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(NeuMatExProjectContext.LastBindManifestPath, Is.EqualTo(r.WrittenPath));
		Assert.That(NeuMatExAddonManagerChrome.BindStatusLine(), Does.Contain(r.WrittenPath));
	}

	// t9 loop 21: a bind-lock manifest belongs to one project folder. Switching projects must drop it.
	[Test]
	public void SwitchingProject_ClearsPreviousBindManifest() {
		string dirA = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "neumatex-switch-a-" + System.IO.Path.GetRandomFileName());
		string dirB = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "neumatex-switch-b-" + System.IO.Path.GetRandomFileName());
		System.IO.Directory.CreateDirectory(dirA);
		System.IO.Directory.CreateDirectory(dirB);
		try {
			string spzA = System.IO.Path.Combine(dirA, "A.spz");
			string spzB = System.IO.Path.Combine(dirB, "B.spz");
			NeuMatExProjectContext.SetLastSpz(spzA);
			System.IO.Directory.CreateDirectory(NeuMatExSessionPersist.ProjectFolderFor(spzA));
			var job = new NeuMatExSessionPersistJob { ProjectOpen = true, ProjectNeuMatExFolder = NeuMatExSessionPersist.ProjectFolderFor(spzA) };
			NeuMatExSessionPersistResult r = NeuMatExSessionPersist.WriteManifest(job, "a_bind.json", "{}");
			Assert.That(r.Ok, Is.True, r.Error);
			NeuMatExProjectContext.SetLastSpz(spzA);
			Assert.That(NeuMatExProjectContext.LastBindManifestPath, Is.EqualTo(r.WrittenPath), "same project keeps its manifest");
			NeuMatExProjectContext.SetLastSpz(spzB);
			Assert.That(NeuMatExProjectContext.LastBindManifestPath, Is.EqualTo(string.Empty), "project B must not show A's bind-lock");
			Assert.That(NeuMatExAddonManagerChrome.BindStatusLine(), Is.EqualTo(string.Empty));
		} finally {
			NeuMatExProjectContext.Clear();
			System.IO.Directory.Delete(dirA, true);
			System.IO.Directory.Delete(dirB, true);
		}
	}

	[Test]
	public void SessionOnly_WriteManifest_DoesNotSetPath() {
		var job = new NeuMatExSessionPersistJob { ProjectOpen = false };
		NeuMatExSessionPersistResult r = NeuMatExSessionPersist.WriteManifest(job, "x_bind.json", "{}");
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(NeuMatExProjectContext.LastBindManifestPath, Is.EqualTo(string.Empty));
	}
}
