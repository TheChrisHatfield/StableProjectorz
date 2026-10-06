using System.IO;
using NUnit.Framework;

/// <summary>Undo restore allocated a 0-size upload texture and then loaded bytes into it.</summary>
public sealed class HuntLoop561ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UndoUpload_SkipsEmptyTarget() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_MGR.cs");
		Assert.That(src, Does.Contain("if (w < 1 || h < 1) return;"));
		Assert.That(src, Does.Contain("if (_uploadStaging == null || _uploadStaging.width != session.Target.width || _uploadStaging.height != session.Target.height)"));
	}
}
