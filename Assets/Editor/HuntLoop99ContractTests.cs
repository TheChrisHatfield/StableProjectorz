using System.IO;
using NUnit.Framework;

/// <summary>
/// Pin drag divided by a collapsed viewport and indexed the pin list without a bounds check.
/// </summary>
public sealed class HuntLoop99ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PinDrag_SkipsCollapsedRectAndBadIndex() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_PinsZone_UI.cs");
		Assert.That(src, Does.Contain("if (Mathf.Abs(rect.width) < 1e-4f || Mathf.Abs(rect.height) < 1e-4f)"));
		Assert.That(src, Does.Contain("if (_cameraPins == null || sensor_ix < 0 || sensor_ix >= _cameraPins.Count) return;"));
		Assert.That(src, Does.Contain("if (_draggedPin == null) return;"));
		Assert.That(src, Does.Contain("if (_pinsDefaults != null)"));
	}
}
