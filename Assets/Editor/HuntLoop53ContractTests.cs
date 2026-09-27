using System;
using System.IO;
using NUnit.Framework;

public sealed class HuntLoop53ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	static string CaseBody(string src, string caseLabel) {
		int i = src.IndexOf(caseLabel, StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0), caseLabel);
		int next = src.IndexOf("\n\t\t\t\t\tcase \"", i + caseLabel.Length, StringComparison.Ordinal);
		if (next < 0) next = Math.Min(src.Length, i + 800);
		return src.Substring(i, next - i);
	}

	[Test]
	public void MutatingCameraAndControlNetCommands_RequirePayloadFields() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("static bool TryReadNamedFloat"));
		Assert.That(src, Does.Contain("static bool TryReadNamedBool"));
		string pos = CaseBody(src, "case \"spz.cmd.set_camera_pos\":");
		Assert.That(pos, Does.Contain("TryReadNamedFloat"));
		Assert.That(pos, Does.Not.Contain("?? 0f"));
		string fov = CaseBody(src, "case \"spz.cmd.set_camera_fov\":");
		Assert.That(fov, Does.Not.Contain("?? 60f"));
		string en = CaseBody(src, "case \"spz.cmd.set_controlnet_unit_enabled\":");
		Assert.That(en, Does.Contain("TryReadNamedBool"));
		Assert.That(en, Does.Not.Contain("?? false"));
		string weight = CaseBody(src, "case \"spz.cmd.set_controlnet_unit_weight\":");
		Assert.That(weight, Does.Not.Contain("?? 1f"));
	}

	[Test]
	public void MultiViewFunctionKeys_IgnoreMissingPovToggles() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs");
		Assert.That(src, Does.Contain("ix >= 0 && ix < _editPOV_toggles.Count"));
		Assert.That(src, Does.Contain("if (_editPOV_toggles == null || _editPOV_toggles.Count == 0) return"));
	}
}
