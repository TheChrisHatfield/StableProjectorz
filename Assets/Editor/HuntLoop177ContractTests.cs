using System.IO;
using NUnit.Framework;

public sealed class HuntLoop177ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportHelperFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Images_ImportHelper.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false)"));
	}

	[Test]
	public void ImportDialog_ClearsTheBusyFlagIfTheBrowserThrows() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Images_ImportHelper.cs");
		int i = src.IndexOf("public void ImportCustomImageButton", System.StringComparison.Ordinal);
		int j = src.IndexOf("public void OnImport_DragAndDrop", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		Assert.That(j, Is.GreaterThan(i));
		string body = src.Substring(i, j - i);
		Assert.That(body.IndexOf("ShowLoadDialog", System.StringComparison.Ordinal),
			Is.LessThan(body.IndexOf("catch (Exception ex)", System.StringComparison.Ordinal)));
		Assert.That(body, Does.Contain("isImporting = false"));
		string drag = src.Substring(j, System.Math.Min(500, src.Length - j));
		Assert.That(drag.IndexOf("if (files == null)", System.StringComparison.Ordinal),
			Is.LessThan(drag.IndexOf("isImporting = true", System.StringComparison.Ordinal)));
	}
}
