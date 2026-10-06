using System.IO;
using NUnit.Framework;

/// <summary>A failed undo unpack still pushed the current pixels onto the redo stack.</summary>
public sealed class HuntLoop630ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UnpackFailure_DoesNotPushCurrentFirst() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_MGR.cs");
		int unpack = src.IndexOf("if (!snap.TryUnpackSlices", System.StringComparison.Ordinal);
		int push = src.IndexOf("if (pushCurrentToRedo) _storage.PushRedo(currentRecord);", System.StringComparison.Ordinal);
		Assert.That(unpack, Is.GreaterThan(0));
		Assert.That(push, Is.GreaterThan(unpack));
	}
}
