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

	[Test]
	public void RestoreThatCannotStart_ClearsTheBusyGateAndReturnsTheSnapshot() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_MGR.cs");
		int start = src.IndexOf("void StartDeferredRestoreCoroutine", System.StringComparison.Ordinal);
		int end = src.IndexOf("void EnsureRestoreScratchMatches", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThan(0));
		Assert.That(end, Is.GreaterThan(start));
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Contain("if (_restoreCrt != null) return;"));
		Assert.That(body, Does.Contain("_isRestoring = false;"));
		Assert.That(body, Does.Contain("_storage.PushUndo(snap);"));
		Assert.That(body, Does.Contain("_storage.PushRedo(snap);"));
	}

	[Test]
	public void ScratchResize_KeepsTheOldBufferUntilTheNewOneExists() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_MGR.cs");
		int i = src.IndexOf("void EnsureRestoreScratchMatches", System.StringComparison.Ordinal);
		int j = src.IndexOf("void EnsureCaptureScratchSlot", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		Assert.That(j, Is.GreaterThan(i));
		string restore = src.Substring(i, j - i);
		int alloc = restore.IndexOf("_scratchRestore = new RenderUdims(", System.StringComparison.Ordinal);
		int drop = restore.IndexOf("previous?.Dispose()", System.StringComparison.Ordinal);
		Assert.That(alloc, Is.GreaterThan(0));
		Assert.That(drop, Is.GreaterThan(alloc));
		string capture = src.Substring(j, System.Math.Min(900, src.Length - j));
		Assert.That(capture.IndexOf("_scratchCapture[slot] = new RenderUdims(", System.StringComparison.Ordinal),
			Is.LessThan(capture.IndexOf("previous?.Dispose()", System.StringComparison.Ordinal)));
	}
}
