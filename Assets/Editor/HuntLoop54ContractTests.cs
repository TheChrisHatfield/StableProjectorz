using System;
using System.IO;
using NUnit.Framework;

public sealed class HuntLoop54ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	static string CaseBody(string src, string caseLabel) {
		int i = src.IndexOf(caseLabel, StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0), caseLabel);
		int next = src.IndexOf("\n\t\t\t\t\tcase \"", i + caseLabel.Length, StringComparison.Ordinal);
		if (next < 0) next = Math.Min(src.Length, i + 900);
		return src.Substring(i, next - i);
	}

	[Test]
	public void MutatingMeshAndProjectionCommands_RequirePayloadFields() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("static bool TryReadNamedUShort"));
		Assert.That(src, Does.Contain("static bool TryReadVec3"));
		string pos = CaseBody(src, "case \"spz.cmd.set_mesh_pos\":");
		Assert.That(pos, Does.Contain("TryReadNamedFloat"));
		Assert.That(pos, Does.Not.Contain("?? 0f"));
		string scale = CaseBody(src, "case \"spz.cmd.set_mesh_scale\":");
		Assert.That(scale, Does.Not.Contain("?? 1f"));
		string proj = CaseBody(src, "case \"spz.cmd.set_projection_camera_rot\":");
		Assert.That(proj, Does.Contain("TryReadNamedFloat"));
		Assert.That(proj, Does.Not.Contain("?? 1f"));
		string batch = CaseBody(src, "case \"spz.cmd.set_mesh_positions\":");
		Assert.That(batch, Does.Contain("TryReadVec3"));
		Assert.That(batch, Does.Not.Contain("?? 0f"));
		string gen = CaseBody(src, "case \"spz.cmd.trigger_texture_generation\":");
		Assert.That(gen, Does.Contain("TryReadNamedBool"));
		Assert.That(gen, Does.Not.Contain("?? false"));
		string prompt = CaseBody(src, "case \"spz.cmd.set_positive_prompt\":");
		Assert.That(prompt, Does.Contain("TryReadNamedString"));
		Assert.That(prompt, Does.Not.Contain("?? \"\""));
		string sky = CaseBody(src, "case \"spz.cmd.set_skybox_color\":");
		Assert.That(sky, Does.Not.Contain("?? 0f"));
		Assert.That(sky, Does.Not.Contain("?? 1f"));
	}
}
